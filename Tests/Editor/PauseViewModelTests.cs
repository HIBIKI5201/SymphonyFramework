using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

using NUnit.Framework;

using SymphonyFramework.FermataModule;

using UnityEngine;
using UnityEngine.TestTools;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     PauseViewModelがServiceの状態変更を表示値へ反映する契約を検証する。
    ///     Unityのライフサイクルに依存しないため、EditModeで直接検証できる。
    /// </summary>
    public sealed class PauseViewModelTests
    {
        /// <summary> 検証用のカテゴリー。 </summary>
        private interface IGameplayCategory : IPausable { }

        /// <summary> 検証用のカテゴリー。 </summary>
        private interface IUiCategory : IPausable { }

        /// <summary> 検証用のポーズ対象。 </summary>
        private sealed class TestPausable : IPausable
        {
            public void Pause() { }
            public void Resume() { }
        }

        /// <summary> ゲームプレイカテゴリーの検証用ポーズ対象。 </summary>
        private sealed class GameplayPausable : IGameplayCategory
        {
            public void Pause() { }
            public void Resume() { }
        }

        /// <summary> UIカテゴリーの検証用ポーズ対象。 </summary>
        private sealed class UiPausable : IUiCategory
        {
            public void Pause() { }
            public void Resume() { }
        }

        private FermataService _service;
        private FermataQuery _query;
        private FermataViewModel _viewModel;

        /// <summary> 各テストごとに独立したViewModelを構築する。 </summary>
        [SetUp]
        public void SetUp()
        {
            var state = new StateEntity();
            var registry = new PausableRegistry();
            _service = new FermataService(state, registry, static _ => true);
            _query = new FermataQuery(state, registry);
            _viewModel = new FermataViewModel(_query, _service);
        }

        /// <summary> ViewModelを破棄して次のテストへ状態を持ち越さない。 </summary>
        [TearDown]
        public void TearDown()
        {
            _viewModel?.Dispose();
            _viewModel = null;
        }

        /// <summary> 引数を省略した生成は拒否される。 </summary>
        [Test]
        public void Constructor_NullArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => new FermataViewModel(null, _service));
            Assert.Throws<ArgumentNullException>(() => new FermataViewModel(_query, null));
        }

        /// <summary> 生成直後はQueryの現在値をそのまま公開する。 </summary>
        [Test]
        public void InitialValue_MatchesQuery()
        {
            Assert.That(_viewModel.State, Is.EqualTo(_query.GetDto()));
            Assert.That(_viewModel.State.IsPaused, Is.False);
            Assert.That(_viewModel.State.PausableSubscriberCount, Is.Zero);
        }

        /// <summary> ポーズ状態の変更が表示値へ反映される。 </summary>
        [Test]
        public void SetPausedAll_UpdatesState()
        {
            _service.SetPausedAll(true);

            Assert.That(_viewModel.State.IsPaused, Is.True);
        }

        /// <summary> 購読件数の変更が表示値へ反映される。 </summary>
        [Test]
        public void Register_UpdatesSubscriberCount()
        {
            var pausable = new TestPausable();

            _service.Register(pausable);
            Assert.That(_viewModel.State.PausableSubscriberCount, Is.EqualTo(1));

            _service.Unregister(pausable);
            Assert.That(_viewModel.State.PausableSubscriberCount, Is.Zero);
        }

        /// <summary> 内容が変わらない場合は通知しない。 </summary>
        [Test]
        public void SameValue_DoesNotNotify()
        {
            _service.SetPausedAll(true);

            int notifiedCount = 0;
            _viewModel.OnStateChanged += _ => notifiedCount++;

            _service.SetPausedAll(true);

            Assert.That(notifiedCount, Is.Zero);
        }

        /// <summary>
        ///     カテゴリーごとの表示値が、登録済みの全カテゴリー分そろう。
        /// </summary>
        /// <remarks>
        ///     状態側だけを見ると、まだ誰も止めていないカテゴリーを取りこぼす。
        /// </remarks>
        [Test]
        public void Categories_IncludeEveryRegisteredCategory()
        {
            _service.Register(new GameplayPausable());
            _service.Register(new UiPausable());

            IReadOnlyList<CategoryDto> categories = _viewModel.State.Categories;

            Assert.That(
                categories.Select(category => category.CategoryName),
                Is.EquivalentTo(new[] { nameof(IGameplayCategory), nameof(IUiCategory) }));
        }

        /// <summary>
        ///     カテゴリーの表示値は表示名の昇順で並ぶ。
        /// </summary>
        /// <remarks>
        ///     **辞書の列挙順は保証されない。** 並びが揺れると、内容が同じでも
        ///     ViewModelが変化として通知してしまう。
        /// </remarks>
        [Test]
        public void Categories_AreSortedByName()
        {
            _service.Register(new UiPausable());
            _service.Register(new GameplayPausable());
            _service.Register(new TestPausable());

            IReadOnlyList<CategoryDto> categories = _viewModel.State.Categories;
            List<string> names = categories.Select(category => category.CategoryName).ToList();

            Assert.That(names, Is.Ordered.Using((IComparer<string>)StringComparer.Ordinal));
        }

        /// <summary> カテゴリーのポーズ状態と件数が表示値へ反映される。 </summary>
        [Test]
        public void Categories_ReflectStateAndCount()
        {
            _service.Register(new GameplayPausable());
            _service.SetPaused(typeof(IGameplayCategory), true);

            CategoryDto category = _viewModel.State.Categories
                .First(item => item.CategoryName == nameof(IGameplayCategory));

            Assert.That(category.IsPaused, Is.True);
            Assert.That(category.PausableCount, Is.EqualTo(1));
        }

        /// <summary>
        ///     カテゴリーの内容が同じなら通知しない。
        /// </summary>
        /// <remarks>
        ///     **一覧を参照で比べると、毎回新しいListを作るQueryでは常に変化扱いになる。**
        ///     ここが壊れると、表示が毎フレーム更新される。
        /// </remarks>
        [Test]
        public void Categories_SameContent_DoesNotNotify()
        {
            _service.Register(new GameplayPausable());
            _service.SetPaused(typeof(IGameplayCategory), true);

            int notifiedCount = 0;
            _viewModel.OnStateChanged += _ => notifiedCount++;

            _service.SetPaused(typeof(IGameplayCategory), true);

            Assert.That(notifiedCount, Is.Zero);
        }

        /// <summary> 購読した時点では通知せず、変化したときに新しい値を通知する。 </summary>
        [Test]
        public void OnStateChanged_NotifiesOnlyAfterChange()
        {
            List<FermataDto> received = new();
            _viewModel.OnStateChanged += received.Add;
            int countOnSubscribe = received.Count;

            _service.SetPausedAll(true);

            Assert.That(countOnSubscribe, Is.Zero);
            Assert.That(received.Count, Is.EqualTo(1));
            Assert.That(received[0].IsPaused, Is.True);
            Assert.That(_viewModel.State, Is.EqualTo(received[0]));
        }

        /// <summary>
        ///     購読者が居る間だけServiceへ接続する。
        /// </summary>
        /// <remarks> 接続したままだと、表示していないときも対象の登録のたびに表示値を組み立てる。 </remarks>
        [Test]
        public void OnStateChanged_ObservesServiceOnlyWhileSubscribed()
        {
            Action<FermataDto> first = _ => { };
            Action<FermataDto> second = _ => { };
            Assert.That(_viewModel.IsObserving, Is.False);

            _viewModel.OnStateChanged += first;
            _viewModel.OnStateChanged += second;
            _viewModel.OnStateChanged -= first;
            Assert.That(_viewModel.IsObserving, Is.True);

            _viewModel.OnStateChanged -= second;
            Assert.That(_viewModel.IsObserving, Is.False);

            _service.SetPausedAll(true);
            Assert.That(_viewModel.State.IsPaused, Is.True, "接続していなくても現在値は読める。");
        }

        /// <summary> 購読者の例外は、残りの購読者とServiceの処理へ波及しない。 </summary>
        [Test]
        public void OnStateChanged_SubscriberException_ContinuesToNextSubscriber()
        {
            LogAssert.Expect(LogType.Exception, new Regex("view failure"));
            int notifiedCount = 0;
            _viewModel.OnStateChanged += _ => throw new InvalidOperationException("view failure");
            _viewModel.OnStateChanged += _ => notifiedCount++;

            Assert.DoesNotThrow(() => _service.SetPausedAll(true));

            Assert.That(notifiedCount, Is.EqualTo(1));
        }

        /// <summary> 破棄後はServiceの変更を反映せず、多重破棄も無害である。 </summary>
        [Test]
        public void Dispose_StopsUpdatesAndIsIdempotent()
        {
            int notifiedCount = 0;
            _viewModel.OnStateChanged += _ => notifiedCount++;

            _viewModel.Dispose();
            _viewModel.Dispose();

            _service.SetPausedAll(true);

            Assert.That(notifiedCount, Is.Zero);
            Assert.That(_viewModel.IsObserving, Is.False);

            Assert.That(_viewModel.State.IsPaused, Is.False);
        }
    }
}
