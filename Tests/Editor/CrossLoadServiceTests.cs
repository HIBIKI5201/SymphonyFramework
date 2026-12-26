using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using SymphonyFramework.AttaccaModule;
using SymphonyFramework.SuiteModule;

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
                Scene("Stage1"),
                Scene("Title"),
                CrossLoadOrderEnum.LoadFirst,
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
                Scene("Title"),
                Scene("Stage3"),
                CrossLoadOrderEnum.LoadFirst,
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

        /// <summary> Suite同士の切り替えでは、どの順序でも共通のシーンを落とさず、眠らせない。 </summary>
        /// <param name="order"> 検証する順序。 </param>
        [TestCase(CrossLoadOrderEnum.LoadFirst)]
        [TestCase(CrossLoadOrderEnum.UnloadFirst)]
        [TestCase(CrossLoadOrderEnum.Parallel)]
        [TestCase(CrossLoadOrderEnum.Overlap)]
        public async Task CrossLoad_SuiteToSuite_KeepsSharedScene(CrossLoadOrderEnum order)
        {
            await ArrangeSuite(Town());

            bool succeeded = await _service.CrossLoad(Town(), Dungeon(), order, null, CancellationToken.None);

            Assert.That(succeeded, Is.True);
            Assert.That(_loader.GetLoadedSceneNames(), Is.EquivalentTo(new[] { "Hud", "DungeonBase", "DungeonNpc" }));
            Assert.That(_loader.Operations, Has.No.Member("Unload:Hud"));
            Assert.That(_loader.Operations, Has.No.Member("Sleep:Hud"));
            Assert.That(_loader.IsDormant("DungeonNpc"), Is.False);
            Assert.That(_registry.ActiveSceneName, Is.EqualTo("DungeonBase"));
            Assert.That(_suiteRegistry.TryGet("Town", out _), Is.False);
            Assert.That(_suiteRegistry.TryGet("Dungeon", out SuiteLoadEntity dungeon), Is.True);
            Assert.That(dungeon.State, Is.EqualTo(SuiteLoadStateEnum.Complete));

            // 共通のシーンは、次のSuiteだけが持ち主になっている。
            Assert.That(_suiteRegistry.IsHeldOnlyBy("Hud", "Dungeon"), Is.True);
            Assert.That(_suiteRegistry.IsExternallyHeld("Hud"), Is.False);
        }

        /// <summary> Suiteは、先の段階の初期化が終わってから次の段階を起こす。 </summary>
        [Test]
        public async Task CrossLoad_ToSuite_WakesInDependencyOrder()
        {
            await Arrange("Stage1");

            await _service.CrossLoad(
                Scene("Stage1"), Dungeon(), CrossLoadOrderEnum.LoadFirst, null, CancellationToken.None);

            Assert.That(IndexOf("LoadDormant:DungeonNpc"), Is.LessThan(IndexOf("Sleep:Stage1")));
            Assert.That(IndexOf("Sleep:Stage1"), Is.LessThan(IndexOf("Wake:DungeonBase")));
            Assert.That(IndexOf("Initialize:DungeonBase"), Is.LessThan(IndexOf("Wake:DungeonNpc")));
        }

        /// <summary> Suiteの一部が初期化に失敗すると、前のSuiteを起こし直し、次のSuiteの差分だけを片付ける。 </summary>
        [Test]
        public async Task CrossLoad_SuiteInitializationFails_RestoresPreviousSuite()
        {
            await ArrangeSuite(Town());
            string previousActive = _registry.ActiveSceneName;
            _loader.FailInitialize("DungeonNpc");

            Exception exception = await Catch(_service.CrossLoad(
                Town(), Dungeon(), CrossLoadOrderEnum.LoadFirst, null, CancellationToken.None));

            Assert.That(exception, Is.InstanceOf<ApplicationException>());
            Assert.That(_loader.GetLoadedSceneNames(), Is.EquivalentTo(new[] { "Hud", "TownBase", "TownNpc" }));
            Assert.That(_loader.IsDormant("TownBase"), Is.False);
            Assert.That(_registry.ActiveSceneName, Is.EqualTo(previousActive));
            Assert.That(_suiteRegistry.TryGet("Dungeon", out _), Is.False);
            Assert.That(_suiteRegistry.IsHeldOnlyBy("Hud", "Town"), Is.True);
        }

        /// <summary> 途中の段階で失敗しても、利用側がロードした後の段階のシーンを消さない。 </summary>
        [Test]
        public async Task CrossLoad_SuiteLoadFails_KeepsUserLoadedSceneInLaterLayer()
        {
            await Arrange("DungeonNpc", "Stage1");
            _loader.FailLoad("DungeonBase");

            bool succeeded = await _service.CrossLoad(
                Scene("Stage1"), Dungeon(), CrossLoadOrderEnum.LoadFirst, null, CancellationToken.None);

            Assert.That(succeeded, Is.False);
            Assert.That(_loader.GetLoadedSceneNames(), Is.EquivalentTo(new[] { "DungeonNpc", "Stage1" }));
        }

        /// <summary> 先に消す順序で次のSuiteに失敗すると、持ち主のいない共通シーンも残さない。 </summary>
        /// <param name="order"> 検証する順序。 </param>
        [TestCase(CrossLoadOrderEnum.UnloadFirst)]
        [TestCase(CrossLoadOrderEnum.Parallel)]
        public async Task CrossLoad_SuiteLoadFailsWithoutPrevious_LeavesOnlyBridge(CrossLoadOrderEnum order)
        {
            await ArrangeSuite(Town());
            _loader.FailLoad("DungeonBase");

            bool succeeded = await _service.CrossLoad(Town(), Dungeon(), order, null, CancellationToken.None);

            Assert.That(succeeded, Is.False);
            Assert.That(_loader.GetLoadedSceneNames(), Is.EquivalentTo(new[] { FakeLoader.BRIDGE }));
            Assert.That(_suiteRegistry.Entities, Is.Empty);
        }

        /// <summary> Suiteからその中の1シーンへ替えると、そのシーンだけが残る。 </summary>
        /// <param name="order"> 検証する順序。 </param>
        [TestCase(CrossLoadOrderEnum.LoadFirst)]
        [TestCase(CrossLoadOrderEnum.UnloadFirst)]
        public async Task CrossLoad_SuiteToOwnScene_KeepsOnlyThatScene(CrossLoadOrderEnum order)
        {
            await ArrangeSuite(Town());

            bool succeeded = await _service.CrossLoad(
                Town(), Scene("Hud"), order, null, CancellationToken.None);

            Assert.That(succeeded, Is.True);
            Assert.That(_loader.GetLoadedSceneNames(), Is.EquivalentTo(new[] { "Hud" }));
            Assert.That(_suiteRegistry.IsHeldByAnyBlock("Hud"), Is.False);
        }

        /// <summary> 永続指定のシーンと、他のSuiteが保持するシーンは、眠らせず消さない。 </summary>
        [Test]
        public async Task CrossLoad_FromSuiteWithPersistentAndSharedScenes_LeavesThemAwake()
        {
            CrossLoadTarget field = Suite(
                "Field", new SuiteEntry("Base", isPersistent: true), new SuiteEntry("Shop"), new SuiteEntry("Grass"));
            await ArrangeSuite(field);
            await ArrangeSuite(Suite("ShopOnly", new SuiteEntry("Shop")));

            await _service.CrossLoad(
                field, Scene("Stage2"), CrossLoadOrderEnum.LoadFirst, null, CancellationToken.None);

            Assert.That(_loader.GetLoadedSceneNames(), Is.EquivalentTo(new[] { "Base", "Shop", "Stage2" }));
            Assert.That(_loader.Operations, Has.No.Member("Sleep:Base"));
            Assert.That(_loader.Operations, Has.No.Member("Sleep:Shop"));
        }

        /// <summary> 依存を解決できないSuiteは、前のシーンを消す前に拒否する。 </summary>
        [Test]
        public async Task CrossLoad_InvalidSuitePlan_ThrowsBeforeUnload()
        {
            await Arrange("Stage1");
            CrossLoadTarget broken = Suite("Broken", new SuiteEntry("A", new[] { "Missing" }));

            Exception exception = await Catch(_service.CrossLoad(
                Scene("Stage1"), broken, CrossLoadOrderEnum.UnloadFirst, null, CancellationToken.None));

            Assert.That(exception, Is.InstanceOf<SuitePlanException>());
            Assert.That(_loader.Operations, Is.Empty);
            AssertPreviousContinues();
        }

        /// <summary> 用意の後は合図まで替わらず、入れ替え、完了の順に進む。 </summary>
        [Test]
        public async Task Prepare_LoadFirst_WaitsForEnterAndComplete()
        {
            await Arrange("Stage1");

            Assert.That(await PrepareStages(CrossLoadOrderEnum.LoadFirst), Is.True);
            Assert.That(_service.Current.State, Is.EqualTo(StrettoStateEnum.Ready));
            Assert.That(_loader.IsDormant("Stage2"), Is.True);
            Assert.That(_loader.IsDormant("Stage1"), Is.False);
            Assert.That(_registry.ActiveSceneName, Is.EqualTo("Stage1"));
            Assert.That(_registry.TryGet("Stage2", out LoadEntity next), Is.True);
            Assert.That(next.State, Is.EqualTo(LoadStateEnum.Loading));

            Assert.That(await _service.Enter(), Is.True);
            Assert.That(await _service.Enter(), Is.True);
            Assert.That(_service.Current.State, Is.EqualTo(StrettoStateEnum.Entered));
            Assert.That(_loader.IsDormant("Stage1"), Is.True);

            Assert.That(await _service.Complete(), Is.True);
            AssertSwitched();
        }

        /// <summary> Enterを省いてCompleteを呼ぶと、入れ替えから行う。 </summary>
        /// <param name="order"> 検証する順序。 </param>
        [TestCase(CrossLoadOrderEnum.LoadFirst)]
        [TestCase(CrossLoadOrderEnum.Overlap)]
        public async Task Complete_WhileReady_EntersFirst(CrossLoadOrderEnum order)
        {
            await Arrange("Stage1");
            await PrepareStages(order);

            Assert.That(await _service.Complete(), Is.True);

            AssertSwitched();
        }

        /// <summary> 用意の後でも入れ替えの後でも、取り消すと前のシーンが続く。 </summary>
        /// <param name="order"> 検証する順序。 </param>
        /// <param name="isEntered"> 入れ替えてから取り消す場合はtrue。 </param>
        [TestCase(CrossLoadOrderEnum.LoadFirst, false)]
        [TestCase(CrossLoadOrderEnum.LoadFirst, true)]
        [TestCase(CrossLoadOrderEnum.Overlap, false)]
        [TestCase(CrossLoadOrderEnum.Overlap, true)]
        public async Task Cancel_AfterPrepare_RestoresPreviousScene(CrossLoadOrderEnum order, bool isEntered)
        {
            await Arrange("Stage1");
            await PrepareStages(order);
            if (isEntered) { await _service.Enter(); }

            Assert.That(await _service.Cancel(), Is.True);

            AssertPreviousContinues();
        }

        /// <summary> 用意の途中で取り消すと、ロードの終了を待って片付け、Prepareはfalseを返す。 </summary>
        [Test]
        public async Task Cancel_WhilePreparing_WaitsForLoad()
        {
            await Arrange("Stage1");
            TaskCompletionSource<bool> loading = _loader.HoldLoad("Stage2");
            Task<bool> prepare = PrepareStages(CrossLoadOrderEnum.LoadFirst);

            Task<bool> cancel = _service.Cancel();
            Assert.That(cancel.IsCompleted, Is.False);

            loading.SetResult(true);
            Assert.That(await cancel, Is.True);
            Assert.That(await prepare, Is.False);
            AssertPreviousContinues();
        }

        /// <summary> 入れ替えの初期化に失敗すると、前のシーンへ戻して切り替えを終える。 </summary>
        [Test]
        public async Task Enter_InitializationFails_EndsCrossLoad()
        {
            await Arrange("Stage1");
            _loader.FailInitialize("Stage2");
            await PrepareStages(CrossLoadOrderEnum.LoadFirst);

            Assert.That(await Catch(_service.Enter()), Is.InstanceOf<ApplicationException>());

            AssertPreviousContinues();
        }

        /// <summary> 用意していない場合と、一括の切り替えの途中では、段階操作を拒否する。 </summary>
        [Test]
        public async Task StagedOperations_WithoutPrepare_Throw()
        {
            await Arrange("Stage1");
            Assert.That(await Catch(_service.Enter()), Is.InstanceOf<InvalidOperationException>());

            TaskCompletionSource<bool> loading = _loader.HoldLoad("Stage2");
            Task<bool> crossLoad = Run(CrossLoadOrderEnum.LoadFirst);
            Assert.That(await Catch(_service.Enter()), Is.InstanceOf<InvalidOperationException>());
            Assert.That(await Catch(_service.Complete()), Is.InstanceOf<InvalidOperationException>());
            Assert.That(await Catch(_service.Cancel()), Is.InstanceOf<InvalidOperationException>());

            loading.SetResult(true);
            Assert.That(await crossLoad, Is.True);
        }

        /// <summary> 段階の変化を、開始から終了まで順に通知する。 </summary>
        [Test]
        public async Task OnStateChanged_LoadFirst_ReportsEveryState()
        {
            await Arrange("Stage1");
            List<StrettoStateEnum?> states = new();
            _service.OnStateChanged += () =>
            {
                StrettoStateEnum? state = _service.Current?.State;
                if (states.Count == 0 || states[states.Count - 1] != state) { states.Add(state); }
            };

            await Run(CrossLoadOrderEnum.LoadFirst);

            Assert.That(states, Is.EqualTo(new StrettoStateEnum?[]
            {
                StrettoStateEnum.Preparing,
                StrettoStateEnum.Entering,
                StrettoStateEnum.Entered,
                StrettoStateEnum.Completing,
                null,
            }));
        }

        /// <summary> 表示用のViewModelは購読中だけ通知し、解除後も現在の切り替えを読み取れる。 </summary>
        [Test]
        public async Task StrettoViewModel_NotifiesOnlyWhileSubscribed()
        {
            await Arrange("Stage1");
            using StrettoViewModel viewModel = new(_service);
            List<StrettoInfo?> received = new();
            Action<StrettoInfo?> subscriber = info => received.Add(info);

            viewModel.OnStrettoChanged += subscriber;
            Assert.That(received, Is.Empty);
            await PrepareStages(CrossLoadOrderEnum.LoadFirst);
            Assert.That(received[received.Count - 1]?.State, Is.EqualTo(StrettoStateEnum.Ready));

            viewModel.OnStrettoChanged -= subscriber;
            int count = received.Count;
            Assert.That(viewModel.Stretto?.State, Is.EqualTo(StrettoStateEnum.Ready));
            await _service.Complete();
            Assert.That(received.Count, Is.EqualTo(count));
            Assert.That(viewModel.Stretto, Is.Null);
        }

        /// <summary> テストごとに、空の追跡状態から始める。 </summary>
        [SetUp]
        public void SetUp()
        {
            _registry = new LoadRegistry();
            _loader = new FakeLoader();
            _loadService = new LoadService(_registry, _loader);
            _suiteRegistry = new SuiteRegistry();
            _suiteService = new SuiteService(_suiteRegistry, new LoadServiceLoader(_loadService), new SuiteEntryReader());
            _service = new CrossLoadService(_registry, _loadService, _loader, _suiteRegistry, _suiteService);
        }

        private LoadRegistry _registry;
        private FakeLoader _loader;
        private LoadService _loadService;
        private SuiteRegistry _suiteRegistry;
        private SuiteService _suiteService;
        private CrossLoadService _service;

        /// <summary> シーン1つを切り替えの対象にする。 </summary>
        /// <param name="sceneName"> シーン名。 </param>
        private static CrossLoadTarget Scene(string sceneName) => new(new Movimento(sceneName));

        /// <summary> Suite1つを切り替えの対象にする。 </summary>
        /// <param name="suiteName"> Suite名。 </param>
        /// <param name="entries"> エントリ一覧。 </param>
        private static CrossLoadTarget Suite(string suiteName, params SuiteEntry[] entries) =>
            new(suiteName, (ulong)suiteName.Length, entries);

        /// <summary> 町のSuite。HudをDungeonと共有する。 </summary>
        private static CrossLoadTarget Town() =>
            Suite("Town", new SuiteEntry("Hud"), new SuiteEntry("TownBase"), new SuiteEntry("TownNpc", new[] { "TownBase" }));

        /// <summary> ダンジョンのSuite。HudをTownと共有する。 </summary>
        private static CrossLoadTarget Dungeon() =>
            Suite(
                "Dungeon",
                new SuiteEntry("Hud"),
                new SuiteEntry("DungeonBase", priority: 5),
                new SuiteEntry("DungeonNpc", new[] { "DungeonBase" }));

        /// <summary> Suiteを通常の手順でロードし、準備で積まれた呼び出しの記録を消す。 </summary>
        /// <param name="suite"> ロードするSuite。 </param>
        private async Task ArrangeSuite(CrossLoadTarget suite)
        {
            await _suiteService.LoadBlock(
                suite.SuiteName, suite.AssetInstanceId, suite.Entries, null, CancellationToken.None);
            _loader.ClearOperations();
        }

        /// <summary> Stage1からStage2への切り替えを用意する。 </summary>
        /// <param name="order"> 切り替えの順序。 </param>
        /// <param name="token"> 渡すトークン。 </param>
        private Task<bool> PrepareStages(CrossLoadOrderEnum order, CancellationToken token = default) =>
            _service.Prepare(Scene("Stage1"), Scene("Stage2"), order, null, token);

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
                Scene("Stage1"),
                Scene("Stage2"),
                order,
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
            public Task InitializeRootObjectsAsync(string sceneName, CancellationToken token)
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
