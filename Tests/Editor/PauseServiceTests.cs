using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

using NUnit.Framework;

using SymphonyFramework.FermataModule;

using UnityEngine;
using UnityEngine.TestTools;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     PauseServiceの契約を検証する。
    ///     Unityのライフサイクルに依存しないため、EditModeで直接検証できる。
    /// </summary>
    public sealed class PauseServiceTests
    {
        /// <summary> 検証用のカテゴリー。 </summary>
        private interface IGameplayCategory : IPausable { }

        /// <summary> 検証用のカテゴリー。 </summary>
        private interface IUiCategory : IPausable { }

        /// <summary> カテゴリーを実装しない検証用のポーズ対象。 </summary>
        private sealed class TestPausable : IPausable
        {
            public int PauseCount { get; private set; }
            public int ResumeCount { get; private set; }

            public void Pause() => PauseCount++;
            public void Resume() => ResumeCount++;
        }

        /// <summary> ゲームプレイカテゴリーの検証用ポーズ対象。 </summary>
        private sealed class GameplayPausable : IGameplayCategory
        {
            public int PauseCount { get; private set; }
            public int ResumeCount { get; private set; }

            public void Pause() => PauseCount++;
            public void Resume() => ResumeCount++;
        }

        /// <summary> UIカテゴリーの検証用ポーズ対象。 </summary>
        private sealed class UiPausable : IUiCategory
        {
            public int PauseCount { get; private set; }
            public int ResumeCount { get; private set; }

            public void Pause() => PauseCount++;
            public void Resume() => ResumeCount++;
        }

        /// <summary> 2カテゴリーに属する検証用ポーズ対象。 </summary>
        private sealed class GameplayAndUiPausable : IGameplayCategory, IUiCategory
        {
            public int PauseCount { get; private set; }
            public int ResumeCount { get; private set; }

            public void Pause() => PauseCount++;
            public void Resume() => ResumeCount++;
        }

        /// <summary> 通知を受けたときに、渡された処理を実行する検証用ポーズ対象。 </summary>
        private sealed class CallbackPausable : IGameplayCategory
        {
            public CallbackPausable(Action onPause, Action onResume = null)
            {
                _onPause = onPause;
                _onResume = onResume;
            }

            public void Pause() => _onPause?.Invoke();
            public void Resume() => _onResume?.Invoke();

            private readonly Action _onPause;
            private readonly Action _onResume;
        }

        /// <summary> 破棄済みとして扱う対象。 </summary>
        private readonly HashSet<IPausable> _destroyed = new();

        private FermataService _service;

        /// <summary> 各テストごとに独立したServiceを構築する。 </summary>
        [SetUp]
        public void SetUp()
        {
            _destroyed.Clear();
            _service = new FermataService(
                new StateEntity(),
                new PausableRegistry(),
                pausable => !_destroyed.Contains(pausable));
        }

        /// <summary> 引数を省略した生成は拒否される。 </summary>
        [Test]
        public void Constructor_NullArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(
                () => new FermataService(null, new PausableRegistry(), _ => true));
            Assert.Throws<ArgumentNullException>(
                () => new FermataService(new StateEntity(), null, _ => true));
            Assert.Throws<ArgumentNullException>(
                () => new FermataService(new StateEntity(), new PausableRegistry(), null));
        }

        /// <summary> ポーズ状態の変更が新しい値とともに1回通知される。 </summary>
        [Test]
        public void SetPausedAll_Changed_NotifiesOnce()
        {
            List<bool> received = new();
            _service.AddPauseChangedHandler(received.Add);

            _service.SetPausedAll(true);

            Assert.That(received, Is.EqualTo(new[] { true }));
            Assert.That(_service.IsPausedAny, Is.True);
        }

        /// <summary>
        ///     **同じ値の再設定では通知しない。**
        ///     従来はPause = trueを2回続けるとIPausable.Pause()が2回呼ばれていた。
        /// </summary>
        [Test]
        public void SetPausedAll_SameValue_DoesNotNotify()
        {
            List<bool> received = new();
            _service.SetPausedAll(true);
            _service.AddPauseChangedHandler(received.Add);

            _service.SetPausedAll(true);

            Assert.That(received, Is.Empty, "同じ値の再設定で通知してはいけない。");
        }

        /// <summary> 登録した対象へ状態に応じたコールバックが届く。 </summary>
        [Test]
        public void Register_ReceivesPauseAndResume()
        {
            TestPausable pausable = new();
            _service.Register(pausable);

            _service.SetPausedAll(true);
            _service.SetPausedAll(false);

            Assert.That(pausable.PauseCount, Is.EqualTo(1));
            Assert.That(pausable.ResumeCount, Is.EqualTo(1));
        }

        /// <summary> 重複登録しても通知は1回だけ届く。 </summary>
        [Test]
        public void Register_Duplicate_DoesNotDoubleNotify()
        {
            TestPausable pausable = new();
            _service.Register(pausable);
            _service.Register(pausable);

            _service.SetPausedAll(true);

            Assert.That(pausable.PauseCount, Is.EqualTo(1));
            Assert.That(_service.PausableSubscriberCount, Is.EqualTo(1));
        }

        /// <summary> 解除後は通知が届かない。 </summary>
        [Test]
        public void Unregister_StopsNotification()
        {
            TestPausable pausable = new();
            _service.Register(pausable);
            _service.Unregister(pausable);

            _service.SetPausedAll(true);

            Assert.That(pausable.PauseCount, Is.Zero);
            Assert.That(_service.PausableSubscriberCount, Is.Zero);
        }

        /// <summary> 未登録の解除は何もしない。 </summary>
        [Test]
        public void Unregister_NotRegistered_IsHarmless()
        {
            Assert.DoesNotThrow(() => _service.Unregister(new TestPausable()));
        }

        /// <summary>
        ///     **カテゴリーを止めても、他のカテゴリーの対象は止まらない。**
        ///     これがこの変更の目的である。
        /// </summary>
        [Test]
        public void SetPaused_OtherCategory_DoesNotNotify()
        {
            GameplayPausable gameplay = new();
            UiPausable ui = new();
            _service.Register(gameplay);
            _service.Register(ui);

            _service.SetPaused(typeof(IGameplayCategory), true);

            Assert.That(gameplay.PauseCount, Is.EqualTo(1));
            Assert.That(ui.PauseCount, Is.Zero, "他のカテゴリーの対象を止めてはいけない。");
        }

        /// <summary>
        ///     カテゴリーを止めても、カテゴリー未指定の対象は止まらない。
        /// </summary>
        [Test]
        public void SetPaused_Category_DoesNotAffectDefaultCategory()
        {
            TestPausable uncategorized = new();
            _service.Register(uncategorized);

            _service.SetPaused(typeof(IGameplayCategory), true);

            Assert.That(uncategorized.PauseCount, Is.Zero);
        }

        /// <summary>
        ///     一括操作は、明示カテゴリーの対象にも既定カテゴリーの対象にも届く。
        /// </summary>
        /// <remarks>
        ///     状態側だけを見ると、まだ誰も止めていないカテゴリーの対象を取りこぼす。
        /// </remarks>
        [Test]
        public void SetPausedAll_NotifiesEveryCategory()
        {
            GameplayPausable gameplay = new();
            UiPausable ui = new();
            TestPausable uncategorized = new();
            _service.Register(gameplay);
            _service.Register(ui);
            _service.Register(uncategorized);

            _service.SetPausedAll(true);

            Assert.That(gameplay.PauseCount, Is.EqualTo(1));
            Assert.That(ui.PauseCount, Is.EqualTo(1));
            Assert.That(uncategorized.PauseCount, Is.EqualTo(1));
        }

        /// <summary>
        ///     **2カテゴリーに属する対象は、片方を解除しても再開しない。**
        ///     停止要因を件数で持たないと、ここで誤って再開する。
        /// </summary>
        [Test]
        public void SetPaused_TwoCategories_ResumesAfterBothCleared()
        {
            GameplayAndUiPausable pausable = new();
            _service.Register(pausable);
            _service.SetPaused(typeof(IGameplayCategory), true);
            _service.SetPaused(typeof(IUiCategory), true);
            int pauseCountAfterSetup = pausable.PauseCount;

            _service.SetPaused(typeof(IGameplayCategory), false);
            int resumeCountAfterFirstRelease = pausable.ResumeCount;
            _service.SetPaused(typeof(IUiCategory), false);

            Assert.That(pauseCountAfterSetup, Is.EqualTo(1), "停止の通知は1回だけ。");
            Assert.That(resumeCountAfterFirstRelease, Is.Zero, "片方が残る間は再開しない。");
            Assert.That(pausable.ResumeCount, Is.EqualTo(1));
        }

        /// <summary>
        ///     ポーズ中に登録した対象は、さかのぼって停止しない。
        /// </summary>
        /// <remarks>
        ///     解除されたときには再開の通知が届く。従来と同じ挙動である。
        /// </remarks>
        [Test]
        public void Register_WhilePaused_DoesNotPauseRetroactively()
        {
            _service.SetPaused(typeof(IGameplayCategory), true);

            GameplayPausable pausable = new();
            _service.Register(pausable);
            int pauseCountAfterRegister = pausable.PauseCount;

            _service.SetPaused(typeof(IGameplayCategory), false);

            Assert.That(pauseCountAfterRegister, Is.Zero, "登録時点では停止を通知しない。");
            Assert.That(pausable.ResumeCount, Is.EqualTo(1));
        }

        /// <summary>
        ///     公開eventは「ポーズ中か否か」の変化でだけ発行する。
        /// </summary>
        /// <remarks>
        ///     カテゴリー単位で毎回発行すると、従来の購読者へ同じ値が連続して届く。
        /// </remarks>
        [Test]
        public void SetPaused_SecondCategory_DoesNotRaiseOnPauseChangedAgain()
        {
            List<bool> received = new();
            _service.SetPaused(typeof(IGameplayCategory), true);
            _service.AddPauseChangedHandler(received.Add);

            _service.SetPaused(typeof(IUiCategory), true);

            Assert.That(received, Is.Empty, "既にポーズ中なら全体の状態は変わらない。");
        }

        /// <summary> 全カテゴリーが解除されたときに公開eventが解除を通知する。 </summary>
        [Test]
        public void SetPaused_LastCategoryReleased_RaisesOnPauseChanged()
        {
            _service.SetPaused(typeof(IGameplayCategory), true);
            _service.SetPaused(typeof(IUiCategory), true);
            List<bool> received = new();
            _service.AddPauseChangedHandler(received.Add);

            _service.SetPaused(typeof(IGameplayCategory), false);
            _service.SetPaused(typeof(IUiCategory), false);

            Assert.That(received, Is.EqualTo(new[] { false }));
        }

        /// <summary> カテゴリー単位のポーズ状態を読み取れる。 </summary>
        [Test]
        public void IsPaused_ReflectsCategoryState()
        {
            _service.SetPaused(typeof(IGameplayCategory), true);

            Assert.That(_service.IsPaused(typeof(IGameplayCategory)), Is.True);
            Assert.That(_service.IsPaused(typeof(IUiCategory)), Is.False);
            Assert.That(_service.IsPausedAny, Is.True);
        }

        /// <summary> カテゴリー単位の購読者へ、そのカテゴリーの変化だけが届く。 </summary>
        [Test]
        public void AddPauseChangedHandler_Category_ReceivesOnlyOwnCategory()
        {
            List<bool> received = new();
            _service.AddPauseChangedHandler(typeof(IGameplayCategory), received.Add);

            _service.SetPaused(typeof(IUiCategory), true);
            _service.SetPaused(typeof(IGameplayCategory), true);

            Assert.That(received, Is.EqualTo(new[] { true }));
        }

        /// <summary> 同じカテゴリーへ複数の購読者を追加できる。 </summary>
        [Test]
        public void AddPauseChangedHandler_Category_SupportsMultipleHandlers()
        {
            int firstCount = 0;
            int secondCount = 0;
            _service.AddPauseChangedHandler(typeof(IGameplayCategory), _ => firstCount++);
            _service.AddPauseChangedHandler(typeof(IGameplayCategory), _ => secondCount++);

            _service.SetPaused(typeof(IGameplayCategory), true);

            Assert.That(firstCount, Is.EqualTo(1));
            Assert.That(secondCount, Is.EqualTo(1));
        }

        /// <summary> カテゴリー単位の購読を解除できる。 </summary>
        [Test]
        public void RemovePauseChangedHandler_Category_StopsNotification()
        {
            List<bool> received = new();
            Action<bool> handler = received.Add;
            _service.AddPauseChangedHandler(typeof(IGameplayCategory), handler);
            _service.RemovePauseChangedHandler(typeof(IGameplayCategory), handler);

            _service.SetPaused(typeof(IGameplayCategory), true);

            Assert.That(received, Is.Empty);
        }

        /// <summary> 未購読のカテゴリーの解除は何もしない。 </summary>
        [Test]
        public void RemovePauseChangedHandler_Category_NotSubscribed_IsHarmless()
        {
            Assert.DoesNotThrow(
                () => _service.RemovePauseChangedHandler(typeof(IGameplayCategory), _ => { }));
        }

        /// <summary> カテゴリーに属する対象の件数を数えられる。 </summary>
        [Test]
        public void CountPausablesIn_CountsOnlyMembers()
        {
            _service.Register(new GameplayPausable());
            _service.Register(new GameplayAndUiPausable());
            _service.Register(new TestPausable());

            Assert.That(_service.CountPausablesIn(typeof(IGameplayCategory)), Is.EqualTo(2));
            Assert.That(_service.CountPausablesIn(typeof(IUiCategory)), Is.EqualTo(1));
            Assert.That(
                _service.CountPausablesIn(CategoryResolver.DefaultCategory),
                Is.EqualTo(1));
        }

        /// <summary> Resetでカテゴリー単位の購読も消える。 </summary>
        [Test]
        public void Reset_ClearsCategoryHandlers()
        {
            List<bool> received = new();
            _service.AddPauseChangedHandler(typeof(IGameplayCategory), received.Add);

            _service.Reset();
            _service.SetPaused(typeof(IGameplayCategory), true);

            Assert.That(received, Is.Empty);
        }

        /// <summary> nullを渡したカテゴリー購読の操作は拒否される。 </summary>
        [Test]
        public void CategoryHandler_NullArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(
                () => _service.AddPauseChangedHandler(null, _ => { }));
            Assert.Throws<ArgumentNullException>(
                () => _service.AddPauseChangedHandler(typeof(IGameplayCategory), null));
            Assert.Throws<ArgumentNullException>(
                () => _service.RemovePauseChangedHandler(null, _ => { }));
            Assert.Throws<ArgumentNullException>(
                () => _service.RemovePauseChangedHandler(typeof(IGameplayCategory), null));
        }

        /// <summary> 登録と解除でも表示向けの状態変更が発行される。購読件数を表示するため。 </summary>
        [Test]
        public void RegisterAndUnregister_RaiseStateChanged()
        {
            int notifiedCount = 0;
            _service.OnStateChanged += () => notifiedCount++;

            TestPausable pausable = new();
            _service.Register(pausable);
            Assert.That(notifiedCount, Is.EqualTo(1));

            _service.Unregister(pausable);
            Assert.That(notifiedCount, Is.EqualTo(2));
        }

        /// <summary>
        ///     表示向けeventの購読者例外は発行側で止める。
        ///     ViewModelの失敗をゲーム側のポーズ処理の失敗にしない。
        /// </summary>
        [Test]
        public void OnStateChanged_SubscriberException_DoesNotFailSetPaused()
        {
            LogAssert.Expect(LogType.Exception, new Regex("view failure"));

            _service.OnStateChanged += () => throw new InvalidOperationException("view failure");

            Assert.DoesNotThrow(() => _service.SetPausedAll(true));
            Assert.That(_service.IsPausedAny, Is.True);
        }

        /// <summary>
        ///     **公開eventの購読者例外は握らない。**
        ///     OnPauseChangedは利用側のゲームロジックが購読するため、
        ///     例外を握り潰すと不具合が見えなくなる。
        /// </summary>
        [Test]
        public void OnPauseChanged_SubscriberException_Propagates()
        {
            _service.AddPauseChangedHandler(_ => throw new InvalidOperationException("game failure"));

            Assert.Throws<InvalidOperationException>(() => _service.SetPausedAll(true));
        }

        /// <summary> 購読者が例外を投げても、残りの購読者へ届けてから伝播する。 </summary>
        [Test]
        public void CategoryHandler_Exception_NotifiesRestBeforePropagating()
        {
            List<string> received = new();
            _service.AddPauseChangedHandler(
                typeof(IGameplayCategory),
                _ => throw new InvalidOperationException("game failure"));
            _service.AddPauseChangedHandler(typeof(IGameplayCategory), _ => received.Add("category"));
            _service.AddPauseChangedHandler(_ => received.Add("overall"));

            Assert.Throws<InvalidOperationException>(
                () => _service.SetPaused(typeof(IGameplayCategory), true));

            Assert.That(received, Is.EqualTo(new[] { "category", "overall" }));
        }

        /// <summary>
        ///     対象が例外を投げても、残りの対象と購読者へ通知が届く。
        /// </summary>
        /// <remarks> 途中で止まると、一部だけが停止した状態で残る。 </remarks>
        [Test]
        public void SetPaused_PausableException_ContinuesNotification()
        {
            LogAssert.Expect(LogType.Exception, new Regex("pause failure"));
            GameplayPausable pausable = new();
            List<bool> received = new();
            _service.Register(new CallbackPausable(
                () => throw new InvalidOperationException("pause failure")));
            _service.Register(pausable);
            _service.AddPauseChangedHandler(received.Add);

            Assert.DoesNotThrow(() => _service.SetPaused(typeof(IGameplayCategory), true));

            Assert.That(pausable.PauseCount, Is.EqualTo(1));
            Assert.That(received, Is.EqualTo(new[] { true }));
        }

        /// <summary> 破棄済みの対象には通知せず、登録を解除する。 </summary>
        [Test]
        public void SetPaused_DestroyedPausable_IsSkippedAndUnregistered()
        {
            GameplayPausable destroyed = new();
            GameplayPausable alive = new();
            _service.Register(destroyed);
            _service.Register(alive);
            _destroyed.Add(destroyed);

            _service.SetPaused(typeof(IGameplayCategory), true);

            Assert.That(destroyed.PauseCount, Is.Zero);
            Assert.That(alive.PauseCount, Is.EqualTo(1));
            Assert.That(_service.PausableSubscriberCount, Is.EqualTo(1));
        }

        /// <summary> 通知の途中で解除された対象には届かない。 </summary>
        [Test]
        public void SetPaused_UnregisteredDuringNotification_IsSkipped()
        {
            GameplayPausable pausable = new();
            _service.Register(new CallbackPausable(() => _service.Unregister(pausable)));
            _service.Register(pausable);

            _service.SetPaused(typeof(IGameplayCategory), true);

            Assert.That(pausable.PauseCount, Is.Zero);
        }

        /// <summary>
        ///     通知の途中で解除しても、全ての対象へ停止、再開の順で届く。
        /// </summary>
        /// <remarks> 割り込ませると再開が先に届き、解除後も止まったままの対象が残る。 </remarks>
        [Test]
        public void SetPaused_ReentrantChange_KeepsNotificationOrder()
        {
            List<string> calls = new();
            List<bool> received = new();
            _service.Register(new CallbackPausable(
                () => _service.SetPaused(typeof(IGameplayCategory), false)));
            _service.Register(new CallbackPausable(
                () => calls.Add("pause"),
                () => calls.Add("resume")));
            _service.AddPauseChangedHandler(received.Add);

            _service.SetPaused(typeof(IGameplayCategory), true);

            Assert.That(calls, Is.EqualTo(new[] { "pause", "resume" }));
            Assert.That(received, Is.EqualTo(new[] { true, false }));
            Assert.That(_service.IsPaused(typeof(IGameplayCategory)), Is.False);
        }

        /// <summary> nullのカテゴリーを渡した操作は拒否される。 </summary>
        [Test]
        public void SetPaused_NullCategory_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _service.SetPaused(null, true));
        }

        /// <summary> Resetで状態と登録が消える。 </summary>
        [Test]
        public void Reset_ClearsStateAndRegistrations()
        {
            GameplayPausable pausable = new();
            _service.Register(pausable);
            _service.SetPausedAll(true);
            int pauseCountBeforeReset = pausable.PauseCount;

            _service.Reset();

            Assert.That(_service.IsPausedAny, Is.False);
            Assert.That(_service.IsPaused(typeof(IGameplayCategory)), Is.False);
            Assert.That(_service.PausableSubscriberCount, Is.Zero);

            _service.SetPausedAll(true);
            Assert.That(
                pausable.PauseCount,
                Is.EqualTo(pauseCountBeforeReset),
                "Reset後は解除済みの対象へ通知しない。");
        }
    }
}
