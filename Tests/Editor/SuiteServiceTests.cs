using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using SymphonyFramework.SuiteModule;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     Suiteの層順ロードと、ブロック外ロードと共存する保持規則を検証する。
    /// </summary>
    public sealed class SuiteServiceTests
    {
        /// <summary>
        ///     依存の無いシーンを先に、依存のあるシーンを後の層でロードする。
        /// </summary>
        [Test]
        public void LoadBlock_Layers_LoadsInDependencyOrder()
        {
            bool result = Load("Town", 1, TownEntries());

            Assert.That(result, Is.True);
            Assert.That(_loader.LoadCalls, Has.Count.EqualTo(2));
            Assert.That(SceneNamesOf(_loader.LoadCalls[0]), Is.EqualTo(new[] { "Base" }));
            Assert.That(SceneNamesOf(_loader.LoadCalls[1]), Is.EqualTo(new[] { "Npc", "Props" }));
        }

        /// <summary>
        ///     同じ層のシーンは1回の呼び出しでまとめて要求する。
        /// </summary>
        [Test]
        public void LoadBlock_SameLayer_RequestsScenesTogether()
        {
            Load("Town", 1, TownEntries());

            Assert.That(_loader.LoadCalls[1], Has.Length.EqualTo(2));
        }

        /// <summary>
        ///     エントリの優先度をロード要求へそのまま渡す。
        /// </summary>
        [Test]
        public void LoadBlock_Priority_IsCarriedToRequest()
        {
            SuiteEntry[] entries = { new("Base", null, 10) };

            Load("Town", 1, entries);

            Assert.That(_loader.LoadCalls[0][0].Priority, Is.EqualTo(10));
        }

        /// <summary>
        ///     他のブロックが保持しているシーンは再ロードしない。
        /// </summary>
        [Test]
        public void LoadBlock_AlreadyLoadedByAnotherBlock_DoesNotReload()
        {
            Load("Town", 1, new SuiteEntry[] { new("Base"), new("Shared") });
            _loader.LoadCalls.Clear();

            Load("Dungeon", 2, new SuiteEntry[] { new("Cave"), new("Shared") });

            Assert.That(SceneNamesOf(_loader.LoadCalls[0]), Is.EqualTo(new[] { "Cave" }));
        }

        /// <summary>
        ///     ブロック外でロード済みのシーンは、ブロックのアンロードでも残す。
        /// </summary>
        [Test]
        public void LoadBlock_LoadedOutsideBlock_MarksExternalHold()
        {
            // 利用側がAttaccaで直接ロードした状態を作る。
            _loader.LoadedScenes.Add("Shared");

            Load("Town", 1, new SuiteEntry[] { new("Base"), new("Shared") });
            Unload("Town", 1);

            Assert.That(_loader.UnloadCalls[0], Is.EqualTo(new[] { "Base" }));
        }

        /// <summary>
        ///     保持が空になったシーンだけをアンロードする。
        /// </summary>
        [Test]
        public void UnloadBlock_LastHolder_UnloadsScene()
        {
            Load("Town", 1, new SuiteEntry[] { new("Base") });

            bool result = Unload("Town", 1);

            Assert.That(result, Is.True);
            Assert.That(_loader.UnloadCalls[0], Is.EqualTo(new[] { "Base" }));
            Assert.That(_loader.LoadedScenes, Does.Not.Contain("Base"));
        }

        /// <summary>
        ///     他のブロックが保持しているシーンはアンロードしない。
        /// </summary>
        [Test]
        public void UnloadBlock_OtherBlockStillHolds_KeepsScene()
        {
            Load("Town", 1, new SuiteEntry[] { new("Base"), new("Shared") });
            Load("Dungeon", 2, new SuiteEntry[] { new("Cave"), new("Shared") });

            Unload("Town", 1);

            Assert.That(_loader.UnloadCalls[0], Is.EqualTo(new[] { "Base" }));
            Assert.That(_loader.LoadedScenes, Does.Contain("Shared"));
        }

        /// <summary>
        ///     永続指定のシーンはブロックのアンロードで落とさない。
        /// </summary>
        [Test]
        public void UnloadBlock_PersistentEntry_KeepsScene()
        {
            SuiteEntry[] entries = { new("Base", null, 0, true), new("Props", new[] { "Base" }) };

            Load("Town", 1, entries);
            Unload("Town", 1);

            Assert.That(_loader.UnloadCalls[0], Is.EqualTo(new[] { "Props" }));
            Assert.That(_loader.LoadedScenes, Does.Contain("Base"));
        }

        /// <summary>
        ///     追跡していないブロックのアンロードは成功として扱う。
        /// </summary>
        [Test]
        public void UnloadBlock_NotTracked_ReturnsTrueWithoutRequest()
        {
            bool result = Unload("Town", 1);

            Assert.That(result, Is.True);
            Assert.That(_loader.UnloadCalls, Is.Empty);
        }

        /// <summary>
        ///     循環依存のブロックはロードを1件も開始しない。
        /// </summary>
        [Test]
        public void LoadBlock_CyclicGraph_ThrowsPlanException()
        {
            SuiteEntry[] entries = { new("A", new[] { "B" }), new("B", new[] { "A" }) };

            Assert.That(
                () => Load("Town", 1, entries),
                Throws.TypeOf<SuitePlanException>());
            Assert.That(_loader.LoadCalls, Is.Empty);
        }

        /// <summary>
        ///     ロードに失敗しても、成立済みのシーンは保持したまま残す。
        /// </summary>
        [Test]
        public void LoadBlock_SceneLoadFails_ReturnsFalseAndKeepsHeldScenes()
        {
            _loader.FailOnScene = "Props";

            bool result = Load("Town", 1, new SuiteEntry[] { new("Base"), new("Props", new[] { "Base" }) });

            Assert.That(result, Is.False);
            Assert.That(_loader.LoadedScenes, Does.Contain("Base"));

            // 保持が残っているため、後からアンロードで片付けられる。
            Unload("Town", 1);
            Assert.That(_loader.UnloadCalls[0], Is.EqualTo(new[] { "Base" }));
        }

        /// <summary>
        ///     キャンセルしてもロード済みのシーンを巻き戻さない。
        /// </summary>
        [Test]
        public void LoadBlock_Canceled_DoesNotUnloadLoadedScenes()
        {
            _loader.CancelOnScene = "Props";

            Assert.That(
                () => Load("Town", 1, new SuiteEntry[] { new("Base"), new("Props", new[] { "Base" }) }),
                Throws.InstanceOf<OperationCanceledException>());

            Assert.That(_loader.LoadedScenes, Does.Contain("Base"));
            Assert.That(_loader.UnloadCalls, Is.Empty);
        }

        /// <summary>
        ///     ロードできなかったシーンの保持を残さず、変更を通知する。
        /// </summary>
        /// <param name="isCanceled"> 失敗ではなくキャンセルさせる場合はtrue。 </param>
        [TestCase(false)]
        [TestCase(true)]
        public void LoadBlock_NotCompleted_ReleasesUnreadySceneAndNotifies(bool isCanceled)
        {
            if (isCanceled) { _loader.CancelOnScene = "Props"; }
            else { _loader.FailOnScene = "Props"; }

            bool isHeldAtLastNotice = true;
            _service.OnStateChanged += () => isHeldAtLastNotice = _registry.IsHeldByAnyBlock("Props");

            try
            {
                Load("Town", 1, new SuiteEntry[] { new("Base"), new("Props", new[] { "Base" }) });
            }
            catch (OperationCanceledException) { }

            Assert.That(isHeldAtLastNotice, Is.False);
            Assert.That(_registry.IsHeldBy("Base", "Town"), Is.True);
        }

        /// <summary>
        ///     初期化中のまま取り消されたシーンの保持を残さない。
        /// </summary>
        [Test]
        public void LoadBlock_CanceledWhileInitializing_ReleasesScene()
        {
            _loader.LoadedScenes.Add("Base");
            _loader.InitializingScenes.Add("Base");
            _loader.CancelOnScene = "Base";

            Assert.That(
                () => Load("Town", 1, new SuiteEntry[] { new("Base") }),
                Throws.InstanceOf<OperationCanceledException>());

            Assert.That(_registry.IsHeldByAnyBlock("Base"), Is.False);
        }

        /// <summary>
        ///     途中の段階で止まった後のアンロードは、まだ保持していない利用側のシーンを消さない。
        /// </summary>
        [Test]
        public void UnloadBlock_AfterPartialLoad_KeepsUserSceneInLaterLayer()
        {
            _loader.LoadedScenes.Add("Ui");
            _loader.FailOnScene = "Base";
            Load("Town", 1, new SuiteEntry[] { new("Base"), new("Ui", new[] { "Base" }) });

            Assert.That(Unload("Town", 1), Is.True);
            Assert.That(_loader.LoadedScenes, Does.Contain("Ui"));
        }

        /// <summary>
        ///     利用側が自分でアンロードしたシーンは、次にブロックがロードすると片付けられる。
        /// </summary>
        [Test]
        public void LoadBlock_ExternalSceneUnloadedByUser_BecomesOwnedByBlock()
        {
            _loader.LoadedScenes.Add("Shared");
            Load("Town", 1, new SuiteEntry[] { new("Shared") });
            Unload("Town", 1);
            _loader.LoadedScenes.Remove("Shared");

            Load("Town", 1, new SuiteEntry[] { new("Shared") });
            Unload("Town", 1);

            Assert.That(_loader.LoadedScenes, Does.Not.Contain("Shared"));
        }

        /// <summary>
        ///     アンロードの途中で止まったブロックをロードし直すと、ロード中の状態から始まる。
        /// </summary>
        [Test]
        public async Task LoadBlock_AfterUnloadFailure_StartsFromLoadingState()
        {
            SuiteEntry[] entries = { new("Base"), new("Props", new[] { "Base" }) };
            Load("Town", 1, entries);
            _loader.UnloadFailOnScene = "Props";
            Unload("Town", 1);
            _loader.HoldLoadOn = new TaskCompletionSource<bool>();

            Task<bool> loading = _service.LoadBlock("Town", 1, entries, null, CancellationToken.None);

            Assert.That(_registry.TryGet("Town", out SuiteLoadEntity entity), Is.True);
            Assert.That(entity.State, Is.EqualTo(SuiteLoadStateEnum.Loading));
            _loader.HoldLoadOn.SetResult(true);
            Assert.That(await loading, Is.True);
        }

        /// <summary>
        ///     同じアセットの再ロードは追加のロードを行わない。
        /// </summary>
        [Test]
        public void LoadBlock_SameAssetTwice_ReturnsTrueWithoutReload()
        {
            Load("Town", 1, TownEntries());
            _loader.LoadCalls.Clear();

            bool result = Load("Town", 1, TownEntries());

            Assert.That(result, Is.True);
            Assert.That(_loader.LoadCalls, Is.Empty);
        }

        /// <summary>
        ///     同じブロックの同時ロードは、1回の実処理を共有する。
        /// </summary>
        [Test]
        public async Task LoadBlock_ConcurrentSameBlock_SharesSingleLoadCall()
        {
            _loader.HoldLoadOn = new TaskCompletionSource<bool>();
            _loader.LoadedScenes.Add("Base");
            SuiteEntry[] entries = { new("Base"), new("Props", new[] { "Base" }) };

            Task<bool> task1 = _service.LoadBlock("Town", 1, entries, null, CancellationToken.None);
            Task<bool> task2 = _service.LoadBlock("Town", 1, entries, null, CancellationToken.None);
            _loader.HoldLoadOn.SetResult(true);

            Assert.That(await task1, Is.True);
            Assert.That(await task2, Is.True);
            Assert.That(_loader.LoadCalls, Has.Count.EqualTo(1));
            Assert.That(SceneNamesOf(_loader.LoadCalls[0]), Is.EqualTo(new[] { "Props" }));
        }

        /// <summary>
        ///     共有したロードの失敗結果を、両方の呼び出しへ返す。
        /// </summary>
        [Test]
        public async Task LoadBlock_ConcurrentSameBlock_SharesFailureResult()
        {
            _loader.HoldLoadOn = new TaskCompletionSource<bool>();
            _loader.LoadedScenes.Add("Base");
            SuiteEntry[] entries = { new("Base"), new("Props", new[] { "Base" }) };

            Task<bool> task1 = _service.LoadBlock("Town", 1, entries, null, CancellationToken.None);
            Task<bool> task2 = _service.LoadBlock("Town", 1, entries, null, CancellationToken.None);
            _loader.HoldLoadOn.SetResult(false);

            Assert.That(await task1, Is.False);
            Assert.That(await task2, Is.False);
        }

        /// <summary>
        ///     ロード失敗後の再試行では、ロード済みの層を要求し直さない。
        /// </summary>
        [Test]
        public void LoadBlock_RetryAfterFailure_OnlyReloadsFailedLayer()
        {
            _loader.FailOnScene = "Props";
            SuiteEntry[] entries = { new("Base"), new("Props", new[] { "Base" }) };

            Assert.That(Load("Town", 1, entries), Is.False);
            _loader.FailOnScene = null;

            Assert.That(Load("Town", 1, entries), Is.True);
            Assert.That(_loader.LoadCalls, Has.Count.EqualTo(3));
            Assert.That(SceneNamesOf(_loader.LoadCalls[2]), Is.EqualTo(new[] { "Props" }));
        }

        /// <summary>
        ///     アンロード実行中の同じブロックへロードを要求すると例外を投げる。
        /// </summary>
        [Test]
        public async Task LoadBlock_WhileUnloading_ThrowsInvalidOperation()
        {
            SuiteEntry[] entries = { new("Base") };
            Load("Town", 1, entries);
            _loader.HoldUnloadOn = new TaskCompletionSource<bool>();

            Task<bool> unloading = _service.UnloadBlock("Town", 1, null, CancellationToken.None);

            Assert.ThrowsAsync<InvalidOperationException>(
                () => _service.LoadBlock("Town", 1, entries, null, CancellationToken.None));

            _loader.HoldUnloadOn.SetResult(true);
            Assert.That(await unloading, Is.True);
        }

        /// <summary>
        ///     同じブロックの同時アンロードは、1回の実処理を共有する。
        /// </summary>
        [Test]
        public async Task UnloadBlock_ConcurrentSameBlock_SharesSingleUnloadCall()
        {
            Load("Town", 1, new SuiteEntry[] { new("Base") });
            _loader.HoldUnloadOn = new TaskCompletionSource<bool>();

            Task<bool> task1 = _service.UnloadBlock("Town", 1, null, CancellationToken.None);
            Task<bool> task2 = _service.UnloadBlock("Town", 1, null, CancellationToken.None);
            _loader.HoldUnloadOn.SetResult(true);

            Assert.That(await task1, Is.True);
            Assert.That(await task2, Is.True);
            Assert.That(_loader.UnloadCalls, Has.Count.EqualTo(1));
        }

        /// <summary>
        ///     ロード実行中の同じブロックへアンロードを要求すると例外を投げる。
        /// </summary>
        [Test]
        public async Task UnloadBlock_WhileLoading_ThrowsInvalidOperation()
        {
            _loader.HoldLoadOn = new TaskCompletionSource<bool>();
            SuiteEntry[] entries = { new("Base") };

            Task<bool> loading = _service.LoadBlock("Town", 1, entries, null, CancellationToken.None);

            Assert.ThrowsAsync<InvalidOperationException>(
                () => _service.UnloadBlock("Town", 1, null, CancellationToken.None));

            _loader.HoldLoadOn.SetResult(true);
            Assert.That(await loading, Is.True);
        }

        /// <summary>
        ///     一部のアンロードに失敗したブロックを追跡したまま残す。
        /// </summary>
        [Test]
        public void UnloadBlock_PartialFailure_KeepsTrackingForRetry()
        {
            SuiteEntry[] entries = { new("Base"), new("Props", new[] { "Base" }) };
            Load("Town", 1, entries);
            _loader.UnloadFailOnScene = "Props";

            bool result = Unload("Town", 1);

            Assert.That(result, Is.False);
            Assert.That(_registry.TryGet("Town", out _), Is.True);
        }

        /// <summary>
        ///     一部失敗後の再アンロードで、残ったシーンを片付ける。
        /// </summary>
        [Test]
        public void UnloadBlock_RetryAfterPartialFailure_UnloadsRemainingScene()
        {
            SuiteEntry[] entries = { new("Base"), new("Props", new[] { "Base" }) };
            Load("Town", 1, entries);
            _loader.UnloadFailOnScene = "Props";
            Assert.That(Unload("Town", 1), Is.False);
            _loader.UnloadFailOnScene = null;

            bool result = Unload("Town", 1);

            Assert.That(result, Is.True);
            Assert.That(_loader.LoadedScenes, Does.Not.Contain("Props"));
            Assert.That(_registry.TryGet("Town", out _), Is.False);
        }

        /// <summary>
        ///     アンロード失敗で停止したブロックは、ロードで再開できる。
        /// </summary>
        [Test]
        public void LoadBlock_AfterUnloadFailure_ResumesWithoutThrowing()
        {
            SuiteEntry[] entries = { new("Base"), new("Props", new[] { "Base" }) };
            Load("Town", 1, entries);
            _loader.UnloadFailOnScene = "Props";
            Assert.That(Unload("Town", 1), Is.False);
            _loader.UnloadFailOnScene = null;

            bool result = Load("Town", 1, entries);

            Assert.That(result, Is.True);
        }

        /// <summary>
        ///     アンロード失敗後にロードを再開しても、残存シーンを再びアンロードできる。
        /// </summary>
        [Test]
        public void UnloadBlock_AfterFailedUnloadAndReload_StillUnloadsRemainingScene()
        {
            SuiteEntry[] entries = { new("Base"), new("Props", new[] { "Base" }) };
            Load("Town", 1, entries);
            _loader.UnloadFailOnScene = "Props";
            Assert.That(Unload("Town", 1), Is.False);
            _loader.UnloadFailOnScene = null;
            Assert.That(Load("Town", 1, entries), Is.True);
            _loader.UnloadCalls.Clear();

            bool result = Unload("Town", 1);

            Assert.That(result, Is.True);
            Assert.That(_loader.UnloadCalls[0], Does.Contain("Props"));
            Assert.That(_loader.LoadedScenes, Does.Not.Contain("Props"));
            Assert.That(_registry.IsExternallyHeld("Props"), Is.False);
        }

        /// <summary>
        ///     共有ロードの待機だけをキャンセルしても、先行する実処理は継続する。
        /// </summary>
        [Test]
        public async Task LoadBlock_WhileLoading_SecondCallerCancelToken_ThrowsOperationCanceled_FirstContinues()
        {
            _loader.HoldLoadOn = new TaskCompletionSource<bool>();
            SuiteEntry[] entries = { new("Base") };
            Task<bool> first = _service.LoadBlock("Town", 1, entries, null, CancellationToken.None);
            CancellationToken canceledToken = new(true);

            Task<bool> second = _service.LoadBlock("Town", 1, entries, null, canceledToken);

            // awaitすると具体的にはTaskCanceledException（OperationCanceledExceptionのサブクラス）になるため、
            // 既存テストと同じくInstanceOfで検証する（ThrowsAsync<OperationCanceledException>は完全一致のみ許容し失敗する）。
            Assert.That(async () => await second, Throws.InstanceOf<OperationCanceledException>());
            _loader.HoldLoadOn.SetResult(true);
            Assert.That(await first, Is.True);
        }

        /// <summary>
        ///     同名の別アセットは、保持が混ざる前に例外で止める。
        /// </summary>
        [Test]
        public void LoadBlock_DuplicateBlockName_ThrowsInvalidOperation()
        {
            Load("Town", 1, TownEntries());

            Assert.That(
                () => Load("Town", 2, TownEntries()),
                Throws.TypeOf<InvalidOperationException>());
        }

        /// <summary>
        ///     進捗は単調非減少で、完了時に1へ到達する。
        /// </summary>
        [Test]
        public void LoadBlock_Progress_ReportsMonotonicallyToOne()
        {
            List<float> reported = new();

            Load("Town", 1, TownEntries(), new BlockProgressRecorder(reported));

            Assert.That(reported, Is.Not.Empty);
            Assert.That(reported[reported.Count - 1], Is.EqualTo(1f).Within(0.0001f));

            for (int index = 1; index < reported.Count; index++)
            {
                Assert.That(reported[index], Is.GreaterThanOrEqualTo(reported[index - 1]));
            }
        }

        /// <summary>
        ///     状態が変わるたびに変更通知を発行する。
        /// </summary>
        [Test]
        public void LoadBlock_StateChanges_RaisesNotification()
        {
            int notificationCount = 0;
            _service.OnStateChanged += () => notificationCount++;

            Load("Town", 1, TownEntries());

            Assert.That(notificationCount, Is.GreaterThan(0));
        }

        /// <summary> 各テストで使う偽のシーン操作。 </summary>
        private FakeBlockSceneLoader _loader;

        /// <summary> 検証対象のService。 </summary>
        private SuiteService _service;

        /// <summary> 検証対象が使う追跡状態。 </summary>
        private SuiteRegistry _registry;

        /// <summary>
        ///     テストごとに追跡状態と偽のシーン操作を作り直す。
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            _loader = new FakeBlockSceneLoader();
            _registry = new SuiteRegistry();
            _service = new SuiteService(_registry, _loader, new SuiteEntryReader());
        }

        /// <summary>
        ///     依存が1段ある標準的なブロックのエントリを作る。
        /// </summary>
        /// <returns> Base に Props と Npc が依存するエントリ一覧。 </returns>
        private static SuiteEntry[] TownEntries() => new SuiteEntry[]
        {
            new("Base"),
            new("Props", new[] { "Base" }),
            new("Npc", new[] { "Base" }),
        };

        /// <summary>
        ///     ロードを同期的に実行する。
        /// </summary>
        /// <param name="suiteName"> ブロック名。 </param>
        /// <param name="assetInstanceId"> アセットのインスタンスID。 </param>
        /// <param name="entries"> エントリ一覧。 </param>
        /// <param name="progress"> 進捗の通知先。 </param>
        /// <returns> ロードに成功した場合はtrue。 </returns>
        private bool Load(
            string suiteName,
            ulong assetInstanceId,
            IReadOnlyList<SuiteEntry> entries,
            IProgress<float> progress = null)
        {
            // 偽のシーン操作は完了済みTaskを返すため、この呼び出しは同期的に終わる。
            return _service
                .LoadBlock(suiteName, assetInstanceId, entries, progress, CancellationToken.None)
                .GetAwaiter()
                .GetResult();
        }

        /// <summary>
        ///     アンロードを同期的に実行する。
        /// </summary>
        /// <param name="suiteName"> ブロック名。 </param>
        /// <param name="assetInstanceId"> アセットのインスタンスID。 </param>
        /// <returns> アンロードに成功した場合はtrue。 </returns>
        private bool Unload(string suiteName, ulong assetInstanceId)
        {
            return _service
                .UnloadBlock(suiteName, assetInstanceId, null, CancellationToken.None)
                .GetAwaiter()
                .GetResult();
        }

        /// <summary>
        ///     ロード要求からシーン名だけを取り出す。
        /// </summary>
        /// <param name="requests"> ロード要求。 </param>
        /// <returns> シーン名の配列。 </returns>
        private static string[] SceneNamesOf(SuiteSceneRequest[] requests)
        {
            string[] sceneNames = new string[requests.Length];
            for (int index = 0; index < requests.Length; index++)
            {
                sceneNames[index] = requests[index].SceneName;
            }

            return sceneNames;
        }

        /// <summary> 通知された進捗を記録するだけの通知先。 </summary>
        private sealed class BlockProgressRecorder : IProgress<float>
        {
            /// <summary>
            ///     記録先の一覧を指定して生成する。
            /// </summary>
            /// <param name="values"> 記録先。 </param>
            internal BlockProgressRecorder(List<float> values)
            {
                _values = values;
            }

            /// <summary>
            ///     進捗を記録する。
            /// </summary>
            /// <param name="value"> 通知された進捗。 </param>
            public void Report(float value) => _values.Add(value);

            private readonly List<float> _values;
        }

        /// <summary> 実際のシーンロードを伴わない検証用のシーン操作。 </summary>
        private sealed class FakeBlockSceneLoader : IBlockLoader
        {
            /// <summary> ロード済みとみなすシーン名。 </summary>
            internal readonly HashSet<string> LoadedScenes = new(StringComparer.Ordinal);

            /// <summary> ロード済みでも、初期化が終わっていないとみなすシーン名。 </summary>
            internal readonly HashSet<string> InitializingScenes = new(StringComparer.Ordinal);

            /// <summary> 受け取ったロード要求。層ごとに1件記録する。 </summary>
            internal readonly List<SuiteSceneRequest[]> LoadCalls = new();

            /// <summary> 受け取ったアンロード要求。層ごとに1件記録する。 </summary>
            internal readonly List<string[]> UnloadCalls = new();

            /// <summary> このシーンを含む層のロードを失敗させる。 </summary>
            internal string FailOnScene;

            /// <summary> このシーンを含む層のロードをキャンセルする。 </summary>
            internal string CancelOnScene;

            /// <summary> 設定中はロード結果が確定するまで処理を保留する。 </summary>
            internal TaskCompletionSource<bool> HoldLoadOn;

            /// <summary> 設定中はアンロード結果が確定するまで処理を保留する。 </summary>
            internal TaskCompletionSource<bool> HoldUnloadOn;

            /// <summary> このシーンを含む層のアンロードを失敗させる。 </summary>
            internal string UnloadFailOnScene;

            /// <summary>
            ///     ロード済みとみなすかを返す。
            /// </summary>
            /// <param name="sceneName"> 確認するシーン名。 </param>
            /// <returns> ロード済みの場合はtrue。 </returns>
            public bool IsSceneLoaded(string sceneName) => LoadedScenes.Contains(sceneName);

            /// <summary>
            ///     ロード済みなら使える状態とみなす。
            /// </summary>
            /// <param name="sceneName"> 確認するシーン名。 </param>
            /// <returns> ロード済みの場合はtrue。 </returns>
            public bool IsSceneReady(string sceneName) => LoadedScenes.Contains(sceneName) && !InitializingScenes.Contains(sceneName);

            /// <summary>
            ///     ロード要求を記録し、指定に応じて失敗またはキャンセルを返す。
            /// </summary>
            /// <param name="requests"> ロード要求。 </param>
            /// <param name="progress"> 進捗の通知先。 </param>
            /// <param name="token"> 中断用トークン。 </param>
            /// <returns> ロード結果。 </returns>
            public async Task<bool> LoadScenesAsync(
                IReadOnlyList<SuiteSceneRequest> requests,
                IProgress<float> progress,
                CancellationToken token)
            {
                SuiteSceneRequest[] snapshot = new SuiteSceneRequest[requests.Count];
                for (int index = 0; index < requests.Count; index++) { snapshot[index] = requests[index]; }

                LoadCalls.Add(snapshot);

                if (Contains(snapshot, CancelOnScene))
                {
                    return await Task.FromCanceled<bool>(new CancellationToken(true));
                }

                if (HoldLoadOn != null && !await HoldLoadOn.Task) { return false; }

                progress?.Report(1f);

                if (Contains(snapshot, FailOnScene)) { return false; }

                foreach (SuiteSceneRequest request in snapshot) { LoadedScenes.Add(request.SceneName); }

                return true;
            }

            /// <summary>
            ///     アンロード要求を記録し、ロード済み集合から取り除く。
            /// </summary>
            /// <param name="sceneNames"> アンロード対象。 </param>
            /// <param name="progress"> 進捗の通知先。 </param>
            /// <param name="token"> 中断用トークン。 </param>
            /// <returns> アンロード結果。 </returns>
            public async Task<bool> UnloadScenesAsync(
                IReadOnlyList<string> sceneNames,
                IProgress<float> progress,
                CancellationToken token)
            {
                string[] snapshot = new string[sceneNames.Count];
                for (int index = 0; index < sceneNames.Count; index++) { snapshot[index] = sceneNames[index]; }

                UnloadCalls.Add(snapshot);
                if (HoldUnloadOn != null && !await HoldUnloadOn.Task) { return false; }

                progress?.Report(1f);

                if (Contains(snapshot, UnloadFailOnScene)) { return false; }

                foreach (string sceneName in snapshot) { LoadedScenes.Remove(sceneName); }

                return true;
            }

            /// <inheritdoc />
            public Task<bool> LoadHeldScenesAsync(
                IReadOnlyList<SuiteSceneRequest> requests,
                IProgress<float> progress) =>
                LoadScenesAsync(requests, progress, CancellationToken.None);

            /// <inheritdoc />
            public Task FinishHeldScenesAsync(IReadOnlyList<SuiteSceneRequest> requests) => Task.CompletedTask;

            /// <inheritdoc />
            public void WakeScene(string sceneName)
            {
            }

            /// <summary>
            ///     指定したシーン名が要求へ含まれるか判定する。
            /// </summary>
            /// <param name="requests"> 判定対象の要求。 </param>
            /// <param name="sceneName"> 探すシーン名。未指定の場合は常にfalse。 </param>
            /// <returns> 含まれる場合はtrue。 </returns>
            private static bool Contains(SuiteSceneRequest[] requests, string sceneName)
            {
                if (sceneName == null) { return false; }

                foreach (SuiteSceneRequest request in requests)
                {
                    if (string.Equals(request.SceneName, sceneName, StringComparison.Ordinal))
                    {
                        return true;
                    }
                }

                return false;
            }

            /// <summary>
            ///     指定したシーン名がアンロード要求へ含まれるか判定する。
            /// </summary>
            /// <param name="sceneNames"> 判定対象の要求。 </param>
            /// <param name="sceneName"> 探すシーン名。未指定の場合は常にfalse。 </param>
            /// <returns> 含まれる場合はtrue。 </returns>
            private static bool Contains(string[] sceneNames, string sceneName)
            {
                if (sceneName == null) { return false; }

                foreach (string current in sceneNames)
                {
                    if (string.Equals(current, sceneName, StringComparison.Ordinal)) { return true; }
                }

                return false;
            }
        }
    }
}
