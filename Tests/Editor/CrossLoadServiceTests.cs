using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using SymphonyFramework.AttaccaModule;

using UnityEngine.SceneManagement;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     呼び出しを記録する偽のILoaderで、切り替えの順序と巻き戻しを検証する。
    /// </summary>
    public sealed class CrossLoadServiceTests
    {
        /// <summary> LoadFirstは、前のシーンを眠らせてから次のシーンを起こし、最後にアンロードする。 </summary>
        [Test]
        public async Task CrossLoad_LoadFirst_SwapsBeforeUnload()
        {
            await Arrange("Stage1");

            bool succeeded = await Run(CrossLoadOrderEnum.LoadFirst);

            Assert.That(succeeded, Is.True);
            Assert.That(_loader.Operations, Is.EqualTo(new[]
            {
                "LoadDormant:Stage2",
                "Sleep:Stage1",
                "Active:Stage2",
                "Wake:Stage2",
                "WaitRegistration",
                "Initialize:Stage2",
                "Unload:Stage1",
            }));
            AssertSwitched();
        }

        /// <summary> UnloadFirstは、残るシーンがあればつなぎを作らず、アンロードを先に終える。 </summary>
        [Test]
        public async Task CrossLoad_UnloadFirstWithOtherScene_UnloadsBeforeLoad()
        {
            await Arrange("Persistent", "Stage1");

            bool succeeded = await Run(CrossLoadOrderEnum.UnloadFirst);

            Assert.That(succeeded, Is.True);
            Assert.That(_loader.Operations, Has.No.Member("CreateBridge"));
            Assert.That(IndexOf("Unload:Stage1"), Is.LessThan(IndexOf("Load:Stage2")));
            Assert.That(_loader.GetLoadedSceneNames(), Is.EquivalentTo(new[] { "Persistent", "Stage2" }));
            Assert.That(_registry.ActiveSceneName, Is.EqualTo("Stage2"));
        }

        /// <summary> 前のシーンしか無い場合は、つなぎのシーンを挟み、終わったら片付ける。 </summary>
        /// <param name="order"> 検証する順序。 </param>
        [TestCase(CrossLoadOrderEnum.UnloadFirst)]
        [TestCase(CrossLoadOrderEnum.Parallel)]
        public async Task CrossLoad_OnlyPreviousSceneLoaded_BridgesAndCleansUp(CrossLoadOrderEnum order)
        {
            await Arrange("Stage1");

            bool succeeded = await Run(order);

            Assert.That(succeeded, Is.True);
            Assert.That(IndexOf("CreateBridge"), Is.LessThan(IndexOf("Unload:Stage1")));
            Assert.That(_loader.HasBridge, Is.False);
            AssertSwitched();
        }

        /// <summary> Parallelは、前のシーンを眠らせてから両方の処理を始める。 </summary>
        [Test]
        public async Task CrossLoad_Parallel_SleepsPreviousBeforeStartingBoth()
        {
            await Arrange("Persistent", "Stage1");
            TaskCompletionSource<bool> unloading = _loader.HoldUnload("Stage1");

            Task<bool> crossLoad = Run(CrossLoadOrderEnum.Parallel);

            // アンロードが終わらないうちに、次のシーンのロードも始まっている。
            Assert.That(crossLoad.IsCompleted, Is.False);
            Assert.That(IndexOf("Sleep:Stage1"), Is.LessThan(IndexOf("Unload:Stage1")));
            Assert.That(_loader.Operations, Has.Member("Load:Stage2"));

            unloading.SetResult(true);
            Assert.That(await crossLoad, Is.True);
            Assert.That(_loader.GetLoadedSceneNames(), Is.EquivalentTo(new[] { "Persistent", "Stage2" }));
        }

        /// <summary> Overlapは、前のシーンを眠らせずに次のシーンの初期化まで終える。 </summary>
        [Test]
        public async Task CrossLoad_Overlap_KeepsPreviousAwakeUntilUnload()
        {
            await Arrange("Stage1");

            bool succeeded = await Run(CrossLoadOrderEnum.Overlap);

            Assert.That(succeeded, Is.True);
            Assert.That(_loader.Operations, Has.No.Member("Sleep:Stage1"));
            Assert.That(IndexOf("Initialize:Stage2"), Is.LessThan(IndexOf("Active:Stage2")));
            Assert.That(IndexOf("Active:Stage2"), Is.LessThan(IndexOf("Unload:Stage1")));
            AssertSwitched();
        }

        /// <summary> 前のシーンを残す順序でロードに失敗すると、前のシーンがそのまま続く。 </summary>
        /// <param name="order"> 検証する順序。 </param>
        [TestCase(CrossLoadOrderEnum.LoadFirst)]
        [TestCase(CrossLoadOrderEnum.Overlap)]
        public async Task CrossLoad_LoadFails_KeepsPreviousScene(CrossLoadOrderEnum order)
        {
            await Arrange("Stage1");
            _loader.FailLoad("Stage2");

            bool succeeded = await Run(order);

            Assert.That(succeeded, Is.False);
            Assert.That(_loader.Operations, Has.No.Member("Sleep:Stage1"));
            AssertPreviousContinues();
        }

        /// <summary> 前のシーンを先に消す順序でロードに失敗すると、つなぎだけが残り、次の切り替えで片付く。 </summary>
        /// <param name="order"> 検証する順序。 </param>
        [TestCase(CrossLoadOrderEnum.UnloadFirst)]
        [TestCase(CrossLoadOrderEnum.Parallel)]
        public async Task CrossLoad_LoadFailsWithoutPrevious_NextCrossLoadRemovesBridge(CrossLoadOrderEnum order)
        {
            await Arrange("Stage1");
            _loader.FailLoad("Stage2");

            Assert.That(await Run(order), Is.False);
            Assert.That(_loader.GetLoadedSceneNames(), Is.EquivalentTo(new[] { FakeLoader.BRIDGE }));

            bool succeeded = await _service.CrossLoad(
                new Stretto(new Movimento("Stage1"), new Movimento("Title")),
                null,
                CancellationToken.None);

            Assert.That(succeeded, Is.True);
            Assert.That(_loader.GetLoadedSceneNames(), Is.EquivalentTo(new[] { "Title" }));
        }

        /// <summary> LoadFirstで初期化に失敗すると、次のシーンを眠らせてから前のシーンを起こし直す。 </summary>
        [Test]
        public async Task CrossLoad_LoadFirstInitializationFails_RestoresPreviousScene()
        {
            await Arrange("Stage1");
            _loader.FailInitialize("Stage2");

            Assert.That(await Catch(Run(CrossLoadOrderEnum.LoadFirst)), Is.InstanceOf<ApplicationException>());

            Assert.That(IndexOf("Sleep:Stage2"), Is.LessThan(IndexOf("Wake:Stage1")));
            AssertPreviousContinues();
        }

        /// <summary> Overlapで初期化に失敗すると、次のシーンだけを片付ける。 </summary>
        [Test]
        public async Task CrossLoad_OverlapInitializationFails_KeepsPreviousScene()
        {
            await Arrange("Stage1");
            _loader.FailInitialize("Stage2");

            Assert.That(await Catch(Run(CrossLoadOrderEnum.Overlap)), Is.InstanceOf<ApplicationException>());

            AssertPreviousContinues();
        }

        /// <summary> 前のシーンが無い順序で初期化に失敗すると、次のシーンも残さない。 </summary>
        /// <param name="order"> 検証する順序。 </param>
        [TestCase(CrossLoadOrderEnum.UnloadFirst)]
        [TestCase(CrossLoadOrderEnum.Parallel)]
        public async Task CrossLoad_InitializationFailsWithoutPrevious_DiscardsNextScene(CrossLoadOrderEnum order)
        {
            await Arrange("Stage1");
            _loader.FailInitialize("Stage2");

            Assert.That(await Catch(Run(order)), Is.InstanceOf<ApplicationException>());

            Assert.That(_loader.GetLoadedSceneNames(), Is.EquivalentTo(new[] { FakeLoader.BRIDGE }));
            Assert.That(_registry.Contains("Stage2"), Is.False);
        }

        /// <summary> 前のシーンを残す順序では、キャンセルするとロードの終了を待って片付ける。 </summary>
        /// <param name="order"> 検証する順序。 </param>
        [TestCase(CrossLoadOrderEnum.LoadFirst)]
        [TestCase(CrossLoadOrderEnum.Overlap)]
        public async Task CrossLoad_CanceledWhileLoading_WaitsThenDiscardsNextScene(CrossLoadOrderEnum order)
        {
            await Arrange("Stage1");
            TaskCompletionSource<bool> loading = _loader.HoldLoad("Stage2");
            using CancellationTokenSource source = new();

            Task<bool> crossLoad = Run(order, source.Token);
            source.Cancel();
            Assert.That(crossLoad.IsCompleted, Is.False);

            loading.SetResult(true);
            Assert.That(await Catch(crossLoad), Is.InstanceOf<OperationCanceledException>());
            AssertPreviousContinues();
        }

        /// <summary> 引き返せない順序は、始めた後のキャンセルを無視して最後まで進める。 </summary>
        [Test]
        public async Task CrossLoad_UnloadFirstCanceledWhileLoading_Completes()
        {
            await Arrange("Stage1");
            TaskCompletionSource<bool> loading = _loader.HoldLoad("Stage2");
            using CancellationTokenSource source = new();

            Task<bool> crossLoad = Run(CrossLoadOrderEnum.UnloadFirst, source.Token);
            source.Cancel();
            loading.SetResult(true);

            Assert.That(await crossLoad, Is.True);
            AssertSwitched();
        }

        /// <summary> 開始前にキャンセル済みなら、どの順序でも何も始めない。 </summary>
        /// <param name="order"> 検証する順序。 </param>
        [TestCase(CrossLoadOrderEnum.LoadFirst)]
        [TestCase(CrossLoadOrderEnum.UnloadFirst)]
        [TestCase(CrossLoadOrderEnum.Parallel)]
        [TestCase(CrossLoadOrderEnum.Overlap)]
        public async Task CrossLoad_AlreadyCanceled_DoesNothing(CrossLoadOrderEnum order)
        {
            await Arrange("Stage1");

            Exception exception = await Catch(Run(order, new CancellationToken(true)));

            Assert.That(exception, Is.InstanceOf<OperationCanceledException>());
            Assert.That(_loader.Operations, Is.Empty);
            Assert.That(_service.IsRunning, Is.False);
        }

        /// <summary> 進行中は対象のシーンだけを示し、2つ目の切り替えを拒否する。 </summary>
        [Test]
        public async Task CrossLoad_WhileRunning_RejectsSecondCrossLoad()
        {
            await Arrange("Stage1");
            TaskCompletionSource<bool> loading = _loader.HoldLoad("Stage2");
            Task<bool> crossLoad = Run(CrossLoadOrderEnum.LoadFirst);

            Assert.That(_service.IsTarget("Stage1"), Is.True);
            Assert.That(_service.IsTarget("Stage2"), Is.True);
            Assert.That(_service.IsTarget("Title"), Is.False);
            Task<bool> second = _service.CrossLoad(
                new Stretto(new Movimento("Title"), new Movimento("Stage3")),
                null,
                CancellationToken.None);
            Assert.That(await Catch(second), Is.InstanceOf<InvalidOperationException>());

            // 拒否された2つ目が、進行中の1つ目の状態を消していない。
            Assert.That(_service.IsRunning, Is.True);
            loading.SetResult(true);
            Assert.That(await crossLoad, Is.True);
            Assert.That(_service.IsTarget("Stage2"), Is.False);
        }

        /// <summary> 単体のロードが進行中のシーンへは切り替えられない。 </summary>
        [Test]
        public async Task CrossLoad_TargetIsLoading_Throws()
        {
            await Arrange("Stage1");
            TaskCompletionSource<bool> loading = _loader.HoldLoad("Stage2");
            Task<bool> load = _loadService.LoadScene(new Movimento("Stage2"));

            Exception exception = await Catch(Run(CrossLoadOrderEnum.LoadFirst));

            Assert.That(exception, Is.InstanceOf<InvalidOperationException>());
            loading.SetResult(true);
            Assert.That(await load, Is.True);
        }

        /// <summary> 切り替え前からロード済みのシーンは、ロードも初期化もやり直さない。 </summary>
        [Test]
        public async Task CrossLoad_NextAlreadyLoaded_OnlySwitches()
        {
            await Arrange("Stage2", "Stage1");

            bool succeeded = await Run(CrossLoadOrderEnum.LoadFirst);

            Assert.That(succeeded, Is.True);
            Assert.That(_loader.Operations, Has.No.Member("LoadDormant:Stage2"));
            Assert.That(_loader.Operations, Has.No.Member("Initialize:Stage2"));
            AssertSwitched();
        }

        /// <summary> 前のシーンがActiveでなければ、優先度の高い常駐シーンのActiveを奪わない。 </summary>
        [Test]
        public async Task CrossLoad_HigherPriorityPersistentActive_KeepsActiveScene()
        {
            await _loadService.LoadScene(new Movimento("Stage1", 1));
            await _loadService.LoadScene(new Movimento("Persistent", 10));

            await Run(CrossLoadOrderEnum.LoadFirst);

            Assert.That(_registry.ActiveSceneName, Is.EqualTo("Persistent"));
        }

        /// <summary> 前のシーンがActiveなら、優先度が低くても次のシーンへActiveを渡す。 </summary>
        [Test]
        public async Task CrossLoad_PreviousActiveWithHigherPriority_ActivatesNextScene()
        {
            await _loadService.LoadScene(new Movimento("Stage1", 10));

            await Run(CrossLoadOrderEnum.LoadFirst);

            Assert.That(_registry.ActiveSceneName, Is.EqualTo("Stage2"));
        }

        /// <summary> 眠っている間はロード完了を通知せず、起こした後に1回だけ通知する。 </summary>
        [Test]
        public async Task CrossLoad_LoadFirst_NotifiesLoadedAfterWake()
        {
            await Arrange("Stage1");
            List<string> operationsAtNotice = null;
            int noticeCount = 0;
            _loadService.RegisterAfterSceneLoad("Stage2", () =>
            {
                noticeCount++;
                operationsAtNotice = new List<string>(_loader.Operations);
            });

            await Run(CrossLoadOrderEnum.LoadFirst);

            Assert.That(noticeCount, Is.EqualTo(1));
            Assert.That(operationsAtNotice, Has.Member("Wake:Stage2"));
        }

        /// <summary> 前のシーンのアンロードに失敗しても、次のシーンで続ける。 </summary>
        [Test]
        public async Task CrossLoad_LoadFirstUnloadFails_ContinuesWithNextScene()
        {
            await Arrange("Stage1");
            _loader.HoldUnload("Stage1").SetResult(false);

            bool succeeded = await Run(CrossLoadOrderEnum.LoadFirst);

            Assert.That(succeeded, Is.False);
            Assert.That(_registry.ActiveSceneName, Is.EqualTo("Stage2"));
            Assert.That(_loader.GetLoadedSceneNames(), Is.EquivalentTo(new[] { "Stage1", "Stage2" }));
        }

        /// <summary> 先に消す順序でアンロードに失敗すると、次のシーンをロードせずに続ける。 </summary>
        [Test]
        public async Task CrossLoad_UnloadFirstUnloadFails_DoesNotLoad()
        {
            await Arrange("Stage1");
            _loader.HoldUnload("Stage1").SetResult(false);

            bool succeeded = await Run(CrossLoadOrderEnum.UnloadFirst);

            Assert.That(succeeded, Is.False);
            Assert.That(_loader.Operations, Has.No.Member("Load:Stage2"));
            AssertPreviousContinues();
        }

        /// <summary> 同時に進めて両方に失敗すると、眠らせた前のシーンを起こして続ける。 </summary>
        [Test]
        public async Task CrossLoad_ParallelBothFail_WakesPreviousScene()
        {
            await Arrange("Stage1");
            _loader.HoldUnload("Stage1").SetResult(false);
            _loader.FailLoad("Stage2");

            bool succeeded = await Run(CrossLoadOrderEnum.Parallel);

            Assert.That(succeeded, Is.False);
            Assert.That(IndexOf("Sleep:Stage1"), Is.LessThan(IndexOf("Wake:Stage1")));
            AssertPreviousContinues();
        }

        /// <summary> テストごとに、空の追跡状態から始める。 </summary>
        [SetUp]
        public void SetUp()
        {
            _registry = new LoadRegistry();
            _loader = new FakeLoader();
            _loadService = new LoadService(_registry, _loader);
            _service = new CrossLoadService(_registry, _loadService, _loader);
        }

        private LoadRegistry _registry;
        private FakeLoader _loader;
        private LoadService _loadService;
        private CrossLoadService _service;

        /// <summary> 指定順にシーンをロードし、準備で積まれた呼び出しの記録を消す。 </summary>
        /// <param name="sceneNames"> ロードするシーン名。最後のものがActiveになる。 </param>
        private async Task Arrange(params string[] sceneNames)
        {
            foreach (string sceneName in sceneNames)
            {
                await _loadService.LoadScene(new Movimento(sceneName));
            }

            _loader.ClearOperations();
        }

        /// <summary> Stage1からStage2への切り替えを実行する。 </summary>
        /// <param name="order"> 切り替えの順序。 </param>
        /// <param name="token"> 渡すトークン。 </param>
        private Task<bool> Run(CrossLoadOrderEnum order, CancellationToken token = default) =>
            _service.CrossLoad(
                new Stretto(new Movimento("Stage1"), new Movimento("Stage2"), order),
                null,
                token);

        /// <summary> 完了を待ち、投げられた例外を返す。 </summary>
        /// <param name="task"> 待つ処理。 </param>
        private static async Task<Exception> Catch(Task task)
        {
            try
            {
                await task;
                return null;
            }
            catch (Exception exception)
            {
                return exception;
            }
        }

        /// <summary> 記録の中で最初に現れる位置を返し、無ければ失敗させる。 </summary>
        /// <param name="operation"> 探す呼び出し。 </param>
        private int IndexOf(string operation)
        {
            Assert.That(_loader.Operations, Has.Member(operation));
            return new List<string>(_loader.Operations).IndexOf(operation);
        }

        /// <summary> Stage2だけが動いている状態を確かめる。 </summary>
        private void AssertSwitched()
        {
            Assert.That(_loader.GetLoadedSceneNames(), Is.EquivalentTo(new[] { "Stage2" }));
            Assert.That(_loader.IsDormant("Stage2"), Is.False);
            Assert.That(_registry.ActiveSceneName, Is.EqualTo("Stage2"));
            Assert.That(_registry.TryGet("Stage2", out LoadEntity entity), Is.True);
            Assert.That(entity.State, Is.EqualTo(LoadStateEnum.Complete));
            Assert.That(_registry.Contains("Stage1"), Is.False);
            Assert.That(_service.IsRunning, Is.False);
        }

        /// <summary> Stage1が起きたまま続いている状態を確かめる。 </summary>
        private void AssertPreviousContinues()
        {
            Assert.That(_loader.GetLoadedSceneNames(), Is.EquivalentTo(new[] { "Stage1" }));
            Assert.That(_loader.IsDormant("Stage1"), Is.False);
            Assert.That(_registry.ActiveSceneName, Is.EqualTo("Stage1"));
            Assert.That(_registry.Contains("Stage2"), Is.False);
            Assert.That(_service.IsRunning, Is.False);
        }

        /// <summary> Unity Scene操作をメモリ上で再現し、呼び出しを順に記録する。 </summary>
        private sealed class FakeLoader : ILoader
        {
            /// <summary> つなぎのシーンの名前。 </summary>
            internal const string BRIDGE = "Bridge";

            /// <inheritdoc />
            public string ActiveSceneName { get; private set; }

            /// <summary> 発生順の呼び出しの記録。 </summary>
            internal IReadOnlyList<string> Operations => _operations;

            /// <summary> つなぎのシーンが残っているか。 </summary>
            internal bool HasBridge => _loaded.Contains(BRIDGE);

            private readonly HashSet<string> _loaded = new(StringComparer.Ordinal);
            private readonly HashSet<string> _dormant = new(StringComparer.Ordinal);
            private readonly HashSet<string> _failingInitializes = new(StringComparer.Ordinal);
            private readonly Dictionary<string, TaskCompletionSource<bool>> _loads = new(StringComparer.Ordinal);
            private readonly Dictionary<string, TaskCompletionSource<bool>> _unloads = new(StringComparer.Ordinal);
            private readonly List<string> _operations = new();

            /// <summary> 呼び出しの記録を消す。 </summary>
            internal void ClearOperations() => _operations.Clear();

            /// <summary> 指定したシーンが眠っているか。 </summary>
            /// <param name="sceneName"> 確かめるシーン名。 </param>
            internal bool IsDormant(string sceneName) => _dormant.Contains(sceneName);

            /// <summary> ロードを失敗させる。 </summary>
            /// <param name="sceneName"> 対象のシーン名。 </param>
            internal void FailLoad(string sceneName) => HoldLoad(sceneName).SetResult(false);

            /// <summary> 初期化で例外を投げさせる。 </summary>
            /// <param name="sceneName"> 対象のシーン名。 </param>
            internal void FailInitialize(string sceneName) => _failingInitializes.Add(sceneName);

            /// <summary> 結果を渡すまでロードを終わらせない。 </summary>
            /// <param name="sceneName"> 対象のシーン名。 </param>
            internal TaskCompletionSource<bool> HoldLoad(string sceneName) => _loads[sceneName] = new();

            /// <summary> 結果を渡すまでアンロードを終わらせない。 </summary>
            /// <param name="sceneName"> 対象のシーン名。 </param>
            internal TaskCompletionSource<bool> HoldUnload(string sceneName) => _unloads[sceneName] = new();

            /// <inheritdoc />
            public IReadOnlyList<string> GetLoadedSceneNames() => new List<string>(_loaded);

            /// <inheritdoc />
            public bool TryGetLoadedScene(string sceneName, out Scene scene)
            {
                scene = default;
                return _loaded.Contains(sceneName);
            }

            /// <inheritdoc />
            public bool TrySetActiveScene(string sceneName)
            {
                if (!_loaded.Contains(sceneName)) { return false; }

                _operations.Add($"Active:{sceneName}");
                ActiveSceneName = sceneName;
                return true;
            }

            /// <inheritdoc />
            public async Task<bool> LoadSceneAsync(
                string sceneName,
                bool isDormant,
                IProgress<float> progress,
                CancellationToken token)
            {
                _operations.Add(isDormant ? $"LoadDormant:{sceneName}" : $"Load:{sceneName}");
                if (_loads.TryGetValue(sceneName, out TaskCompletionSource<bool> held)
                    && !await held.Task)
                {
                    return false;
                }

                _loaded.Add(sceneName);
                if (isDormant) { _dormant.Add(sceneName); }

                return true;
            }

            /// <inheritdoc />
            public async Task<bool> UnloadSceneAsync(
                string sceneName,
                IProgress<float> progress,
                CancellationToken token)
            {
                _operations.Add($"Unload:{sceneName}");

                // Unityは最後の1シーンをアンロードできない。
                if (_loaded.Count <= 1) { return false; }

                if (_unloads.TryGetValue(sceneName, out TaskCompletionSource<bool> held)
                    && !await held.Task)
                {
                    return false;
                }

                _loaded.Remove(sceneName);
                _dormant.Remove(sceneName);
                return true;
            }

            /// <inheritdoc />
            public Task InitializeRootObjectsAsync(string sceneName)
            {
                _operations.Add($"Initialize:{sceneName}");
                return _failingInitializes.Contains(sceneName)
                    ? Task.FromException(new ApplicationException(sceneName))
                    : Task.CompletedTask;
            }

            /// <inheritdoc />
            public void SleepScene(string sceneName)
            {
                if (_loaded.Contains(sceneName) && _dormant.Add(sceneName))
                {
                    _operations.Add($"Sleep:{sceneName}");
                }
            }

            /// <inheritdoc />
            public void WakeScene(string sceneName)
            {
                if (_dormant.Remove(sceneName)) { _operations.Add($"Wake:{sceneName}"); }
            }

            /// <inheritdoc />
            public Task WaitForAutoRegistrationAsync()
            {
                _operations.Add("WaitRegistration");
                return Task.CompletedTask;
            }

            /// <inheritdoc />
            public void CreateBridgeScene()
            {
                _operations.Add("CreateBridge");
                _loaded.Add(BRIDGE);
            }

            /// <inheritdoc />
            public Task RemoveBridgeSceneAsync()
            {
                _loaded.Remove(BRIDGE);
                return Task.CompletedTask;
            }
        }
    }
}
