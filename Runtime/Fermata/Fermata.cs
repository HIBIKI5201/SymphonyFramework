using System;

using SymphonyFramework.Exceptions;

using Object = UnityEngine.Object;

namespace SymphonyFramework.FermataModule
{
    /// <summary>
    ///     ポーズ状態の操作とポーズ対応の待機APIを提供する。
    /// </summary>
    /// <remarks> 引数を検証し、状態操作を<see cref="FermataService"/>へ委譲する。 </remarks>
    public static partial class Fermata
    {
        #region 外部向けAPI

        /// <summary>
        ///     ポーズ機構の管理状態を取得する。
        /// </summary>
        /// <returns> 現在のポーズ状態と購読件数。 </returns>
        /// <exception cref="NotInitializedException"> 初期化前に呼び出した場合。 </exception>
        public static Info GetPauseInfo()
        {
            return EnsureQuery().GetInfo();
        }

        /// <summary>
        ///     カテゴリーのポーズ状態を設定する。
        /// </summary>
        /// <typeparam name="TCategory"> 対象のカテゴリー。 </typeparam>
        /// <param name="isPaused"> 設定するポーズ状態。 </param>
        /// <remarks>
        ///     カテゴリーは<see cref="IPausable"/>を継承した空のinterfaceで表す。
        ///     そのカテゴリーを実装した対象だけが停止し、他のカテゴリーの対象は動き続ける。
        ///     <see cref="IPausable"/>自身を指定すると、カテゴリーを明示していない対象を操作する。
        /// </remarks>
        /// <exception cref="NotInitializedException"> 初期化前に呼び出した場合。 </exception>
        /// <exception cref="ArgumentException"> TCategoryがinterfaceでない場合。 </exception>
        public static void SetPause<TCategory>(bool isPaused)
            where TCategory : IPausable
        {
            FermataService service = EnsureInitialized();
            CategoryResolver.ValidateOperableCategory(typeof(TCategory), nameof(TCategory));

            service.SetPaused(typeof(TCategory), isPaused);
        }

        /// <summary>
        ///     カテゴリーがポーズ中かどうかを返す。
        /// </summary>
        /// <typeparam name="TCategory"> 対象のカテゴリー。 </typeparam>
        /// <returns> ポーズ中の場合はtrue。 </returns>
        /// <remarks> 一度も止めていないカテゴリーはfalseを返す。 </remarks>
        /// <exception cref="NotInitializedException"> 初期化前に呼び出した場合。 </exception>
        /// <exception cref="ArgumentException"> TCategoryがinterfaceでない場合。 </exception>
        public static bool IsPaused<TCategory>()
            where TCategory : IPausable
        {
            FermataService service = EnsureInitialized();
            CategoryResolver.ValidateOperableCategory(typeof(TCategory), nameof(TCategory));

            return service.IsPaused(typeof(TCategory));
        }

        /// <summary>
        ///     登録済みの全カテゴリーへポーズ状態を設定する。
        /// </summary>
        /// <param name="isPaused"> 設定するポーズ状態。 </param>
        /// <remarks>
        ///     **「全部止める」はカテゴリーではなく操作である。** 全体を表すカテゴリー型を
        ///     作ると、利用側が「それも実装するべきか」を毎回考えることになる。
        /// </remarks>
        /// <exception cref="NotInitializedException"> 初期化前に呼び出した場合。 </exception>
        public static void SetPauseAll(bool isPaused)
        {
            EnsureInitialized().SetPausedAll(isPaused);
        }

        /// <summary>
        ///     どれか1つでもカテゴリーがポーズ中かどうかを返す。
        /// </summary>
        /// <returns> 1つでもポーズ中の場合はtrue。 </returns>
        /// <exception cref="NotInitializedException"> 初期化前に呼び出した場合。 </exception>
        public static bool IsPausedAny()
        {
            return EnsureInitialized().IsPausedAny;
        }

        /// <summary>
        ///     全カテゴリーをまとめたポーズ状態（いずれかがポーズ中か）が変化したときの通知を購読する。
        /// </summary>
        /// <param name="handler"> 新しいポーズ状態を受け取る処理。 </param>
        /// <remarks> 同じ値の再設定では通知しない。 </remarks>
        /// <exception cref="NotInitializedException"> 初期化前に呼び出した場合。 </exception>
        /// <exception cref="ArgumentNullException"> handlerがnullの場合。 </exception>
        public static void AddPauseChangedHandler(Action<bool> handler)
        {
            EnsureInitialized().AddPauseChangedHandler(handler);
        }

        /// <summary>
        ///     全カテゴリーをまとめたポーズ状態の通知の購読を解除する。
        /// </summary>
        /// <param name="handler"> 購読時に渡した処理。 </param>
        /// <remarks> 未初期化の場合は何も登録されていないものとして扱い、何もしない。 </remarks>
        /// <exception cref="ArgumentNullException"> handlerがnullの場合。 </exception>
        public static void RemovePauseChangedHandler(Action<bool> handler)
        {
            // Play Modeの終了では、シーンの破棄より先にFrameworkが終わる。その後の解除は失敗ではない。
            _service?.RemovePauseChangedHandler(handler);
        }

        /// <summary>
        ///     カテゴリーのポーズ状態が変化したときの通知を購読する。
        /// </summary>
        /// <typeparam name="TCategory"> 対象のカテゴリー。 </typeparam>
        /// <param name="handler"> 新しいポーズ状態を受け取る処理。 </param>
        /// <remarks>
        ///     **eventはジェネリックにできないためメソッドで提供する。** C#で型パラメータを
        ///     持てるのはメソッドと型だけであり、eventはメンバーであるため書けない。
        /// </remarks>
        /// <exception cref="NotInitializedException"> 初期化前に呼び出した場合。 </exception>
        /// <exception cref="ArgumentNullException"> handlerがnullの場合。 </exception>
        /// <exception cref="ArgumentException"> TCategoryがinterfaceでない場合。 </exception>
        public static void AddPauseChangedHandler<TCategory>(Action<bool> handler)
            where TCategory : IPausable
        {
            FermataService service = EnsureInitialized();
            CategoryResolver.ValidateOperableCategory(typeof(TCategory), nameof(TCategory));

            service.AddPauseChangedHandler(typeof(TCategory), handler);
        }

        /// <summary>
        ///     カテゴリーのポーズ状態の通知の購読を解除する。
        /// </summary>
        /// <typeparam name="TCategory"> 対象のカテゴリー。 </typeparam>
        /// <param name="handler"> 購読時に渡した処理。 </param>
        /// <remarks> 未初期化の場合は何も登録されていないものとして扱い、何もしない。 </remarks>
        /// <exception cref="ArgumentNullException"> handlerがnullの場合。 </exception>
        /// <exception cref="ArgumentException"> TCategoryがinterfaceでない場合。 </exception>
        public static void RemovePauseChangedHandler<TCategory>(Action<bool> handler)
            where TCategory : IPausable
        {
            if (handler == null) { throw new ArgumentNullException(nameof(handler)); }

            CategoryResolver.ValidateOperableCategory(typeof(TCategory), nameof(TCategory));

            // Play Modeの終了では、シーンの破棄より先にFrameworkが終わる。その後の解除は失敗ではない。
            _service?.RemovePauseChangedHandler(typeof(TCategory), handler);
        }

        /// <summary>
        ///     カテゴリー単位の管理状態を取得する。
        /// </summary>
        /// <typeparam name="TCategory"> 対象のカテゴリー。 </typeparam>
        /// <returns> そのカテゴリーのポーズ状態と、属する対象の件数。 </returns>
        /// <exception cref="NotInitializedException"> 初期化前に呼び出した場合。 </exception>
        /// <exception cref="ArgumentException"> TCategoryがinterfaceでない場合。 </exception>
        public static Info GetPauseInfo<TCategory>()
            where TCategory : IPausable
        {
            FermataQuery query = EnsureQuery();
            CategoryResolver.ValidateOperableCategory(typeof(TCategory), nameof(TCategory));

            return query.GetInfo(typeof(TCategory));
        }

        /// <summary>
        ///     ポーズ状態の変更通知へ登録する。
        /// </summary>
        /// <param name="pausable"> ポーズ通知を受け取る対象。 </param>
        /// <remarks> 対象が実装しているカテゴリーのポーズ状態が変わったときに、Pause / Resumeを呼ぶ。 </remarks>
        /// <exception cref="NotInitializedException"> 初期化前に呼び出した場合。 </exception>
        public static void Register(IPausable pausable)
        {
            // PauseとResumeを同じ対象へ通知できるよう、Serviceへ購読を委譲する。
            EnsureInitialized().Register(pausable);
        }

        /// <summary>
        ///     ポーズ状態の変更通知から解除する。
        /// </summary>
        /// <param name="pausable"> ポーズ通知を解除する対象。 </param>
        /// <remarks> 未初期化の場合は何も登録されていないものとして扱い、何もしない。 </remarks>
        /// <exception cref="ArgumentNullException"> pausableがnullの場合。 </exception>
        public static void Unregister(IPausable pausable)
        {
            if (pausable == null) { throw new ArgumentNullException(nameof(pausable)); }

            // Play Modeの終了では、シーンの破棄より先にFrameworkが終わる。その後の解除は失敗ではない。
            _service?.Unregister(pausable);
        }

        #endregion

        #region 内部処理

        private static FermataService _service;
        private static FermataQuery _query;
        private static FermataViewModel _viewModel;

        /// <summary>
        ///     Compositionから内部レイヤーが結合済みであることを確認する。
        /// </summary>
        /// <returns> 処理を委譲するService。 </returns>
        private static FermataService EnsureInitialized()
        {
            return _service ?? throw new NotInitializedException(typeof(Fermata));
        }

        /// <summary>
        ///     Compositionから読み取り層が結合済みであることを確認する。
        /// </summary>
        /// <returns> 状態を読み取るQuery。 </returns>
        private static FermataQuery EnsureQuery()
        {
            return _query ?? throw new NotInitializedException(typeof(Fermata));
        }

        /// <summary>
        ///     ポーズ対象へ通知できるかを判定する。
        /// </summary>
        /// <param name="pausable"> 判定する対象。 </param>
        /// <returns> 破棄済みのUnityオブジェクトの場合だけfalse。 </returns>
        /// <remarks> interface型のままではUnity独自のnull判定が働かないため、Unityの型へ戻して比べる。 </remarks>
        private static bool IsAlive(IPausable pausable)
        {
            return pausable is not Object unityObject || unityObject != null;
        }

        /// <summary> Fermataが初期化済みかどうか。 </summary>
        internal static bool IsInitialized => _service != null;

        /// <summary> 状態表示に接続するためのViewModel。未初期化の場合はnull。 </summary>
        internal static FermataViewModel CurrentViewModel => _viewModel;

        /// <summary>
        ///     ポーズ状態とイベント購読を初期状態へ戻し、内部レイヤーを結合する。
        /// </summary>
        internal static void Initialize()
        {
            // Domain Reloadなしで再初期化されても、前回の状態と購読を残さない。
            ResetRuntimeState();

            // 状態と購読を共有するService、Query、ViewModelを同じCompositionで結合する。
            StateEntity state = new();
            PausableRegistry registry = new();
            _service = new FermataService(state, registry, IsAlive);
            _query = new FermataQuery(state, registry);
            _viewModel = new FermataViewModel(_query, _service);
        }

        /// <summary>
        ///     ポーズ状態とイベント購読を消去して未初期化状態へ戻す。
        /// </summary>
        internal static void ResetRuntimeState()
        {
            // 表示側を通知元から切り離してから、ゲームロジックの購読と状態を消去する。
            _viewModel?.Dispose();
            _service?.Reset();

            // Domain Reloadなしの次回初期化で古い内部層を再利用しない。
            _viewModel = null;
            _query = null;
            _service = null;
        }

        #endregion
    }
}
