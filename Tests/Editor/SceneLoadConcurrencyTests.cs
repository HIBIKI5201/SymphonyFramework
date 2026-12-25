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
    ///     進行中の処理が重なったとき、途中で取り消されたとき、初期化に失敗したときのLoadServiceを検証する。
    /// </summary>
    public sealed class SceneLoadConcurrencyTests
    {
        /// <summary> 同じシーンの並行ロードは、Unityのロードを1回だけ行い、同じ結果を返す。 </summary>
        [Test]
        public async Task LoadScene_Concurrent_SharesSingleLoad()
        {
            TaskCompletionSource<bool> loading = _loader.HoldLoad("Game");

            Task<bool> first = _service.LoadScene(new Movimento("Game"));
            Task<bool> second = _service.LoadScene(new Movimento("Game"));
            loading.SetResult(true);

            Assert.That(await first, Is.True);
            Assert.That(await second, Is.True);
            Assert.That(CountOf("Load:Game"), Is.EqualTo(1));
            Assert.That(CountOf("Initialize:Game"), Is.EqualTo(1));
        }

        /// <summary> 1人がキャンセルしても、残りの呼び出し側のためにロードを続ける。 </summary>
        [Test]
        public async Task LoadScene_OneOfTwoCallersCanceled_KeepsLoading()
        {
            TaskCompletionSource<bool> loading = _loader.HoldLoad("Game");
            using CancellationTokenSource source = new();

            Task<bool> first = _service.LoadScene(new Movimento("Game"), token: source.Token);
            Task<bool> second = _service.LoadScene(new Movimento("Game"));
            source.Cancel();
            loading.SetResult(true);

            Assert.That(await Catch(first), Is.InstanceOf<OperationCanceledException>());
            Assert.That(await second, Is.True);
            AssertState("Game", LoadStateEnum.Complete);
        }

        /// <summary> 全員がキャンセルしたロードは、終わった後に片付けてシーンも追跡も残さない。 </summary>
        [Test]
        public async Task LoadScene_AllCallersCanceled_UnloadsAfterLoad()
        {
            TaskCompletionSource<bool> loading = _loader.HoldLoad("Game");
            using CancellationTokenSource source = new();

            Task<bool> load = _service.LoadScene(new Movimento("Game"), token: source.Token);
            source.Cancel();
            Assert.That(await Catch(load), Is.InstanceOf<OperationCanceledException>());
            loading.SetResult(true);

            Assert.That(_loader.GetLoadedSceneNames(), Is.Empty);
            Assert.That(_registry.Contains("Game"), Is.False);
            Assert.That(_loader.Operations, Has.No.Member("Initialize:Game"));
        }

        /// <summary> 取り消したロードの片付けを待ってから、同じシーンをロードし直す。 </summary>
        [Test]
        public async Task LoadScene_AfterAbandonedLoad_ReloadsScene()
        {
            TaskCompletionSource<bool> loading = _loader.HoldLoad("Game");
            using CancellationTokenSource source = new();
            Task<bool> canceled = _service.LoadScene(new Movimento("Game"), token: source.Token);
            source.Cancel();
            await Catch(canceled);

            Task<bool> retry = _service.LoadScene(new Movimento("Game"));
            Assert.That(CountOf("Load:Game"), Is.EqualTo(1));
            loading.SetResult(true);

            Assert.That(await retry, Is.True);
            Assert.That(
                _loader.Operations,
                Is.EqualTo(new[] { "Load:Game", "Unload:Game", "Load:Game", "Initialize:Game", "Active:Game" }));
        }

        /// <summary> 初期化中に全員がキャンセルすると、初期化へ伝えてからシーンを片付ける。 </summary>
        [Test]
        public async Task LoadScene_CanceledWhileInitializing_CancelsInitializationAndUnloads()
        {
            TaskCompletionSource<bool> initializing = _loader.HoldInitialize("Game");
            using CancellationTokenSource source = new();

            Task<bool> load = _service.LoadScene(new Movimento("Game"), token: source.Token);
            source.Cancel();

            Assert.That(await Catch(load), Is.InstanceOf<OperationCanceledException>());
            Assert.That(_loader.InitializeToken.IsCancellationRequested, Is.True);

            // 初期化が走っている間は、足元のシーンを消さない。
            Assert.That(_loader.GetLoadedSceneNames(), Is.EquivalentTo(new[] { "Game" }));
            initializing.SetResult(true);
            Assert.That(_loader.GetLoadedSceneNames(), Is.Empty);
        }

        /// <summary> 初期化が終わるまで、完了状態にも、Activeにも、完了通知にも進まない。 </summary>
        [Test]
        public async Task LoadScene_WhileInitializing_DoesNotPublishCompletion()
        {
            TaskCompletionSource<bool> initializing = _loader.HoldInitialize("Game");
            int noticeCount = 0;
            _service.RegisterAfterSceneLoad("Game", () => noticeCount++);

            Task<bool> load = _service.LoadScene(new Movimento("Game"));

            AssertState("Game", LoadStateEnum.Loading);
            Assert.That(_service.IsSceneReady("Game"), Is.False);
            Assert.That(_loader.ActiveSceneName, Is.Null);
            Assert.That(noticeCount, Is.Zero);

            // 状態の照会や登録が、初期化中のシーンを完了扱いにしない。
            _service.TryGetLoadedScene("Game", out _);
            _service.TryRegisterLoadedScene(new Movimento("Game", 3));
            AssertState("Game", LoadStateEnum.Loading);

            initializing.SetResult(true);
            Assert.That(await load, Is.True);
            Assert.That(_service.IsSceneReady("Game"), Is.True);
            Assert.That(noticeCount, Is.EqualTo(1));
        }

        /// <summary> 初期化に失敗したシーンは片付け、元のActive Sceneを保つ。 </summary>
        [Test]
        public async Task LoadScene_InitializationFails_RollsBack()
        {
            await _service.LoadScene(new Movimento("Base"));
            _loader.FailInitialize("Game");
            int noticeCount = 0;
            _service.RegisterAfterSceneLoad("Game", () => noticeCount++);

            Exception exception = await Catch(_service.LoadScene(new Movimento("Game", 5)));

            Assert.That(exception, Is.InstanceOf<ApplicationException>());
            Assert.That(_loader.GetLoadedSceneNames(), Is.EquivalentTo(new[] { "Base" }));
            Assert.That(_registry.Contains("Game"), Is.False);
            Assert.That(_registry.ActiveSceneName, Is.EqualTo("Base"));
            Assert.That(noticeCount, Is.Zero);
        }

        /// <summary> ロード中のシーンの状態を尋ねても、追跡を失わない。 </summary>
        [Test]
        public async Task TryGetLoadedScene_WhileLoading_KeepsTracking()
        {
            TaskCompletionSource<bool> loading = _loader.HoldLoad("Game");
            Task<bool> load = _service.LoadScene(new Movimento("Game"));

            Assert.That(_service.TryGetLoadedScene("Game", out _), Is.False);
            Assert.That(_service.TrySetActiveScene("Game"), Is.False);

            AssertState("Game", LoadStateEnum.Loading);
            loading.SetResult(true);
            Assert.That(await load, Is.True);
            AssertState("Game", LoadStateEnum.Complete);
        }

        /// <summary> ロード中のアンロードは、ロードの終了を待ってから行う。 </summary>
        [Test]
        public async Task UnloadScene_WhileLoading_WaitsForLoad()
        {
            TaskCompletionSource<bool> loading = _loader.HoldLoad("Game");
            Task<bool> load = _service.LoadScene(new Movimento("Game"));

            Task<bool> unload = _service.UnloadScene("Game");
            Assert.That(unload.IsCompleted, Is.False);
            loading.SetResult(true);

            Assert.That(await load, Is.True);
            Assert.That(await unload, Is.True);
            Assert.That(_loader.GetLoadedSceneNames(), Is.Empty);
            Assert.That(_registry.Contains("Game"), Is.False);
        }

        /// <summary> アンロード中のロードは、アンロードの終了を待ってからロードし直す。 </summary>
        [Test]
        public async Task LoadScene_WhileUnloading_WaitsForUnload()
        {
            await _service.LoadScene(new Movimento("Game"));
            TaskCompletionSource<bool> unloading = _loader.HoldUnload("Game");
            Task<bool> unload = _service.UnloadScene("Game");

            Task<bool> load = _service.LoadScene(new Movimento("Game"));
            Assert.That(CountOf("Load:Game"), Is.EqualTo(1));
            unloading.SetResult(true);

            Assert.That(await unload, Is.True);
            Assert.That(await load, Is.True);
            Assert.That(CountOf("Load:Game"), Is.EqualTo(2));
            AssertState("Game", LoadStateEnum.Complete);
        }

        /// <summary> アンロードの待機をキャンセルしても、処理は最後まで進み、アンロード中の状態を残さない。 </summary>
        [Test]
        public async Task UnloadScene_Canceled_FinishesInBackground()
        {
            await _service.LoadScene(new Movimento("Game"));
            TaskCompletionSource<bool> unloading = _loader.HoldUnload("Game");
            using CancellationTokenSource source = new();

            Task<bool> unload = _service.UnloadScene("Game", token: source.Token);
            source.Cancel();
            Assert.That(await Catch(unload), Is.InstanceOf<OperationCanceledException>());
            unloading.SetResult(true);

            Assert.That(_registry.Contains("Game"), Is.False);
        }

        /// <summary> アンロードが例外で終わっても、残ったシーンを完了状態へ戻す。 </summary>
        [Test]
        public async Task UnloadScene_LoaderThrows_RestoresCompleteState()
        {
            await _service.LoadScene(new Movimento("Game"));
            _loader.HoldUnload("Game").SetException(new ApplicationException());

            Assert.That(await Catch(_service.UnloadScene("Game")), Is.InstanceOf<ApplicationException>());

            AssertState("Game", LoadStateEnum.Complete);
        }

        /// <summary> Singleは、前のシーンを眠らせて初期化を終えてから、前のシーンをアンロードする。 </summary>
        [Test]
        public async Task LoadScene_Single_InitializesBeforeUnloadingPrevious()
        {
            await _service.LoadScene(new Movimento("Title", 5));
            _loader.ClearOperations();

            Assert.That(await LoadSingle("Game"), Is.True);

            Assert.That(_loader.Operations, Is.EqualTo(new[]
            {
                "LoadDormant:Game",
                "Sleep:Title",
                "Active:Game",
                "Wake:Game",
                "WaitRegistration",
                "Initialize:Game",
                "Unload:Title",
                "Active:Game",
            }));
            Assert.That(_loader.GetLoadedSceneNames(), Is.EquivalentTo(new[] { "Game" }));
        }

        /// <summary> Singleで初期化に失敗すると、前のシーンを起こして元へ戻す。 </summary>
        [Test]
        public async Task LoadScene_SingleInitializationFails_RestoresPrevious()
        {
            await _service.LoadScene(new Movimento("Title"));
            _loader.FailInitialize("Game");

            Assert.That(await Catch(LoadSingle("Game")), Is.InstanceOf<ApplicationException>());

            Assert.That(_loader.GetLoadedSceneNames(), Is.EquivalentTo(new[] { "Title" }));
            Assert.That(_loader.IsDormant("Title"), Is.False);
            Assert.That(_registry.ActiveSceneName, Is.EqualTo("Title"));
            AssertState("Title", LoadStateEnum.Complete);
        }

        /// <summary> Singleは、保持されているシーンを眠らせず、アンロードもしない。 </summary>
        [Test]
        public async Task LoadScene_Single_KeepsHeldScene()
        {
            _heldScenes.Add("SuiteBase");
            await _service.LoadScene(new Movimento("SuiteBase"));
            await _service.LoadScene(new Movimento("Title"));

            Assert.That(await LoadSingle("Game"), Is.True);

            Assert.That(_loader.GetLoadedSceneNames(), Is.EquivalentTo(new[] { "SuiteBase", "Game" }));
            Assert.That(_loader.Operations, Has.No.Member("Sleep:SuiteBase"));
        }

        /// <summary> 新しいシーンの初期化が追加でロードしたシーンは、Singleの整理で消さない。 </summary>
        [Test]
        public async Task LoadScene_Single_KeepsSceneLoadedDuringInitialization()
        {
            await _service.LoadScene(new Movimento("Title"));
            TaskCompletionSource<bool> initializing = _loader.HoldInitialize("Game");

            Task<bool> single = LoadSingle("Game");
            await _service.LoadScene(new Movimento("Hud", -1));
            initializing.SetResult(true);

            Assert.That(await single, Is.True);
            Assert.That(_loader.GetLoadedSceneNames(), Is.EquivalentTo(new[] { "Hud", "Game" }));
        }

        /// <summary> 2つのSingleが重なっても、互いを待ち合って止まらない。 </summary>
        [Test]
        public async Task LoadScene_ConcurrentSingles_BothFinish()
        {
            await _service.LoadScene(new Movimento("Title"));
            TaskCompletionSource<bool> firstInitializing = _loader.HoldInitialize("A");
            TaskCompletionSource<bool> secondInitializing = _loader.HoldInitialize("B");

            Task<bool> first = LoadSingle("A");
            Task<bool> second = LoadSingle("B");
            firstInitializing.SetResult(true);
            secondInitializing.SetResult(true);

            Task finished = await Task.WhenAny(Task.WhenAll(first, second), Task.Delay(5000));
            Assert.That(first.IsCompleted && second.IsCompleted, Is.True, finished.Status.ToString());
            Assert.That(_loader.GetLoadedSceneNames(), Has.No.Member("Title"));
        }

        /// <summary> テストごとに、空の追跡状態から始める。 </summary>
        [SetUp]
        public void SetUp()
        {
            _registry = new LoadRegistry();
            _loader = new FakeLoader();
            _heldScenes = new HashSet<string>(StringComparer.Ordinal);
            _service = new LoadService(_registry, _loader, _heldScenes.Contains);
        }

        private LoadRegistry _registry;
        private FakeLoader _loader;
        private HashSet<string> _heldScenes;
        private LoadService _service;

        /// <summary> Single相当でロードする。 </summary>
        /// <param name="sceneName"> ロードするシーン名。 </param>
        private Task<bool> LoadSingle(string sceneName) =>
            _service.LoadScene(new Movimento(sceneName), mode: LoadSceneMode.Single);

        /// <summary> 記録に現れた回数を数える。 </summary>
        /// <param name="operation"> 数える呼び出し。 </param>
        private int CountOf(string operation)
        {
            int count = 0;
            foreach (string current in _loader.Operations)
            {
                if (current == operation) { count++; }
            }

            return count;
        }

        /// <summary> 追跡中のシーンの状態を確かめる。 </summary>
        /// <param name="sceneName"> 確かめるシーン名。 </param>
        /// <param name="state"> 期待する状態。 </param>
        private void AssertState(string sceneName, LoadStateEnum state)
        {
            Assert.That(_registry.TryGet(sceneName, out LoadEntity entity), Is.True);
            Assert.That(entity.State, Is.EqualTo(state));
        }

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

        /// <summary> Unity Scene操作をメモリ上で再現し、呼び出しを順に記録する。 </summary>
        private sealed class FakeLoader : ILoader
        {
            /// <inheritdoc />
            public string ActiveSceneName { get; private set; }

            /// <summary> 発生順の呼び出しの記録。 </summary>
            internal IReadOnlyList<string> Operations => _operations;

            /// <summary> 最後に始まった初期化へ渡されたトークン。 </summary>
            internal CancellationToken InitializeToken { get; private set; }

            private readonly HashSet<string> _loaded = new(StringComparer.Ordinal);
            private readonly HashSet<string> _dormant = new(StringComparer.Ordinal);
            private readonly Dictionary<string, TaskCompletionSource<bool>> _loads = new(StringComparer.Ordinal);
            private readonly Dictionary<string, TaskCompletionSource<bool>> _unloads = new(StringComparer.Ordinal);
            private readonly Dictionary<string, TaskCompletionSource<bool>> _initializes = new(StringComparer.Ordinal);
            private readonly List<string> _operations = new();

            /// <summary> 呼び出しの記録を消す。 </summary>
            internal void ClearOperations() => _operations.Clear();

            /// <summary> 指定したシーンが眠っているか。 </summary>
            /// <param name="sceneName"> 確かめるシーン名。 </param>
            internal bool IsDormant(string sceneName) => _dormant.Contains(sceneName);

            /// <summary> 結果を渡すまでロードを終わらせない。 </summary>
            /// <param name="sceneName"> 対象のシーン名。 </param>
            internal TaskCompletionSource<bool> HoldLoad(string sceneName) => _loads[sceneName] = new();

            /// <summary> 結果を渡すまでアンロードを終わらせない。 </summary>
            /// <param name="sceneName"> 対象のシーン名。 </param>
            internal TaskCompletionSource<bool> HoldUnload(string sceneName) => _unloads[sceneName] = new();

            /// <summary> 結果を渡すまで初期化を終わらせない。 </summary>
            /// <param name="sceneName"> 対象のシーン名。 </param>
            internal TaskCompletionSource<bool> HoldInitialize(string sceneName) => _initializes[sceneName] = new();

            /// <summary> 初期化で例外を投げさせる。 </summary>
            /// <param name="sceneName"> 対象のシーン名。 </param>
            internal void FailInitialize(string sceneName) =>
                HoldInitialize(sceneName).SetException(new ApplicationException());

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
                if (_loads.TryGetValue(sceneName, out TaskCompletionSource<bool> hold) && !await hold.Task)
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
                if (_unloads.TryGetValue(sceneName, out TaskCompletionSource<bool> hold) && !await hold.Task)
                {
                    return false;
                }

                _dormant.Remove(sceneName);
                return _loaded.Remove(sceneName);
            }

            /// <inheritdoc />
            public async Task InitializeRootObjectsAsync(string sceneName, CancellationToken token)
            {
                _operations.Add($"Initialize:{sceneName}");
                InitializeToken = token;
                if (_initializes.TryGetValue(sceneName, out TaskCompletionSource<bool> hold)) { await hold.Task; }
            }

            /// <inheritdoc />
            public void SleepScene(string sceneName)
            {
                _operations.Add($"Sleep:{sceneName}");
                _dormant.Add(sceneName);
            }

            /// <inheritdoc />
            public void WakeScene(string sceneName)
            {
                _operations.Add($"Wake:{sceneName}");
                _dormant.Remove(sceneName);
            }

            /// <inheritdoc />
            public Task WaitForAutoRegistrationAsync()
            {
                _operations.Add("WaitRegistration");
                return Task.CompletedTask;
            }

            /// <inheritdoc />
            public void CreateBridgeScene() { }

            /// <inheritdoc />
            public Task RemoveBridgeSceneAsync() => Task.CompletedTask;
        }
    }
}
