using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using SymphonyFramework.AttaccaModule;

using UnityEngine.SceneManagement;

namespace SymphonyFramework.Tests
{
    /// <summary> SceneLoadViewModelの初期値、通知抑制、購読解除を検証する。 </summary>
    public sealed class SceneLoadViewModelTests
    {
        /// <summary> 生成時にQueryの現在値を一覧として公開する。 </summary>
        [Test]
        public void Constructor_TrackedScene_ExposesInitialDtos()
        {
            var registry = new LoadRegistry();
            registry.RegisterLoaded(new Movimento("Game", 4));
            var service = new LoadService(registry, new FakeSceneLoader());
            using var viewModel = new LoadViewModel(
                new LoadQuery(registry, service));

            IReadOnlyList<LoadDto> sceneDtos = viewModel.Scenes;

            Assert.That(sceneDtos, Has.Count.EqualTo(1));
            Assert.That(sceneDtos[0].SceneName, Is.EqualTo("Game"));
            Assert.That(sceneDtos[0].Priority, Is.EqualTo(4));
        }

        /// <summary> Service eventを受けると最新Dto一覧を通知する。 </summary>
        [Test]
        public void ServiceStateChanged_NewScene_NotifiesLatestDtos()
        {
            var registry = new LoadRegistry();
            var loader = new FakeSceneLoader();
            var service = new LoadService(registry, loader);
            using var viewModel = new LoadViewModel(
                new LoadQuery(registry, service));
            IReadOnlyList<LoadDto> notified = null;
            viewModel.OnScenesChanged += sceneDtos => notified = sceneDtos;
            loader.AddLoadedScene("Game");

            service.TryRegisterLoadedScene(new Movimento("Game", 6));

            Assert.That(notified, Is.Not.Null);
            Assert.That(notified, Has.Count.EqualTo(1));
            Assert.That(notified[0].SceneName, Is.EqualTo("Game"));
            Assert.That(notified[0].Priority, Is.EqualTo(6));
        }

        /// <summary> Serviceが同じ状態を通知してもDto内容が同じなら再通知しない。 </summary>
        [Test]
        public void ServiceStateChanged_SameDtoContent_DoesNotNotifyAgain()
        {
            var registry = new LoadRegistry();
            var loader = new FakeSceneLoader();
            var service = new LoadService(registry, loader);
            using var viewModel = new LoadViewModel(
                new LoadQuery(registry, service));
            int notificationCount = 0;
            viewModel.OnScenesChanged += _ => notificationCount++;
            loader.AddLoadedScene("Game");
            var request = new Movimento("Game", 2);

            service.TryRegisterLoadedScene(request);
            service.TryRegisterLoadedScene(request);

            Assert.That(notificationCount, Is.EqualTo(1));
        }

        /// <summary> 購読者がいない間に変わった状態も、読み取った時点の値で返す。 </summary>
        [Test]
        public void Scenes_AfterLastUnsubscribe_ReturnsCurrentState()
        {
            var registry = new LoadRegistry();
            var loader = new FakeSceneLoader();
            var service = new LoadService(registry, loader);
            using var viewModel = new LoadViewModel(new LoadQuery(registry, service));
            int notificationCount = 0;
            Action<IReadOnlyList<LoadDto>> handler = _ => notificationCount++;
            viewModel.OnScenesChanged += handler;
            viewModel.OnScenesChanged -= handler;
            loader.AddLoadedScene("Game");

            service.TryRegisterLoadedScene(new Movimento("Game"));

            Assert.That(notificationCount, Is.Zero);
            Assert.That(viewModel.Scenes, Has.Count.EqualTo(1));
        }

        /// <summary> Dispose後はService eventから切り離される。 </summary>
        [Test]
        public void Dispose_ServiceStateChanges_DoesNotNotifySubscribers()
        {
            var registry = new LoadRegistry();
            var loader = new FakeSceneLoader();
            var service = new LoadService(registry, loader);
            var viewModel = new LoadViewModel(
                new LoadQuery(registry, service));
            int notificationCount = 0;
            viewModel.OnScenesChanged += _ => notificationCount++;
            viewModel.Dispose();
            loader.AddLoadedScene("Game");

            service.TryRegisterLoadedScene(new Movimento("Game"));

            Assert.That(notificationCount, Is.Zero);
            Assert.DoesNotThrow(viewModel.Dispose);
        }

        /// <summary> テスト用にロード済みSceneだけをメモリ上で管理する。 </summary>
        private sealed class FakeSceneLoader : ILoader
        {
            /// <inheritdoc />
            public string ActiveSceneName { get; private set; }

            private readonly HashSet<string> _loadedSceneNames =
                new(StringComparer.Ordinal);

            /// <summary> 指定Sceneをロード済み一覧へ追加する。 </summary>
            /// <param name="sceneName"> 追加するScene名。 </param>
            internal void AddLoadedScene(string sceneName)
            {
                _loadedSceneNames.Add(sceneName);
            }

            /// <inheritdoc />
            public IReadOnlyList<string> GetLoadedSceneNames()
            {
                return new List<string>(_loadedSceneNames);
            }

            /// <inheritdoc />
            public bool TryGetLoadedScene(string sceneName, out Scene scene)
            {
                scene = default;
                return _loadedSceneNames.Contains(sceneName);
            }

            /// <inheritdoc />
            public bool TrySetActiveScene(string sceneName)
            {
                if (!_loadedSceneNames.Contains(sceneName))
                {
                    return false;
                }

                ActiveSceneName = sceneName;
                return true;
            }

            /// <inheritdoc />
            public Task<bool> LoadSceneAsync(
                string sceneName,
                bool isDormant,
                IProgress<float> progress,
                CancellationToken token)
            {
                token.ThrowIfCancellationRequested();
                _loadedSceneNames.Add(sceneName);
                progress?.Report(1f);
                return Task.FromResult(true);
            }

            /// <inheritdoc />
            public Task<bool> UnloadSceneAsync(
                string sceneName,
                IProgress<float> progress,
                CancellationToken token)
            {
                token.ThrowIfCancellationRequested();
                bool removed = _loadedSceneNames.Remove(sceneName);
                progress?.Report(1f);
                return Task.FromResult(removed);
            }

            /// <inheritdoc />
            public Task InitializeRootObjectsAsync(string sceneName, CancellationToken token)
            {
                return Task.CompletedTask;
            }

            /// <inheritdoc />
            public void SleepScene(string sceneName) { }

            /// <inheritdoc />
            public void WakeScene(string sceneName) { }

            /// <inheritdoc />
            public Task WaitForAutoRegistrationAsync() => Task.CompletedTask;

            /// <inheritdoc />
            public void CreateBridgeScene() { }

            /// <inheritdoc />
            public Task RemoveBridgeSceneAsync() => Task.CompletedTask;
        }
    }
}
