using System;
using System.Collections;
using System.Threading;

using SymphonyFramework.Exceptions;

using UnityEngine;
using Object = UnityEngine.Object;

namespace SymphonyFramework.FermataModule
{
    /// <summary>
    ///     ポーズ状態の操作とポーズ対応の待機APIを提供する。
    /// </summary>
    /// <remarks> 引数を検証し、状態操作を<see cref="FermataService"/>へ委譲する。 </remarks>
    public static class Fermata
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
        ///     全カテゴリーのポーズ状態を考慮して次のフレームまで待機する。
        /// </summary>
        /// <param name="token"> 待機を中断するためのトークン。 </param>
        public static Awaitable NextFrameAsync(CancellationToken token = default)
        {
            return NextFrameCoreAsync(static query => query.IsPausedAny, token);
        }

        /// <summary>
        ///     カテゴリーのポーズ状態を考慮して次のフレームまで待機する。
        /// </summary>
        /// <typeparam name="TCategory"> 対象のカテゴリー。 </typeparam>
        /// <param name="token"> 待機を中断するためのトークン。 </param>
        /// <returns> 待機処理を表すAwaitable。 </returns>
        /// <exception cref="ArgumentException"> TCategoryがinterfaceでない場合。 </exception>
        public static Awaitable NextFrameAsync<TCategory>(CancellationToken token = default)
            where TCategory : IPausable
        {
            CategoryResolver.ValidateOperableCategory(typeof(TCategory), nameof(TCategory));

            return NextFrameCoreAsync(static query => query.IsPaused(typeof(TCategory)), token);
        }

        /// <summary>
        ///     いずれかのカテゴリーがポーズ中の時間を除外して指定秒数を待機する。
        /// </summary>
        /// <param name="seconds"> ポーズ時間を除いて待機する秒数。 </param>
        /// <returns> Unity Coroutineで実行するEnumerator。 </returns>
        public static IEnumerator WaitForSeconds(float seconds)
        {
            return WaitForSecondsCore(static query => query.IsPausedAny, seconds, nameof(seconds));
        }

        /// <summary>
        ///     カテゴリーのポーズ時間を除外して指定秒数を待機する。
        /// </summary>
        /// <typeparam name="TCategory"> 対象のカテゴリー。 </typeparam>
        /// <param name="seconds"> ポーズ時間を除いて待機する秒数。 </param>
        /// <returns> Unity Coroutineで実行するEnumerator。 </returns>
        /// <remarks>
        ///     **検証は最初のMoveNextまで遅延する。** Enumeratorを返すだけの呼び出しでは
        ///     まだ何も実行されないという、従来からの挙動を保っている。
        /// </remarks>
        public static IEnumerator WaitForSeconds<TCategory>(float seconds)
            where TCategory : IPausable
        {
            return WaitForSecondsCore(
                static query => query.IsPaused(typeof(TCategory)), seconds, nameof(seconds),
                typeof(TCategory));
        }

        /// <summary>
        ///     いずれかのカテゴリーがポーズ中の時間を除外して指定秒数を非同期に待機する。
        /// </summary>
        /// <param name="seconds"> ポーズ時間を除いて待機する秒数。 </param>
        /// <param name="token"> 待機を中断するためのトークン。 </param>
        /// <returns> 待機処理を表すAwaitable。 </returns>
        public static Awaitable WaitForSecondsAsync(float seconds, CancellationToken token = default)
        {
            return WaitForSecondsCoreAsync(static query => query.IsPausedAny, seconds, nameof(seconds), token);
        }

        /// <summary>
        ///     カテゴリーのポーズ時間を除外して指定秒数を非同期に待機する。
        /// </summary>
        /// <typeparam name="TCategory"> 対象のカテゴリー。 </typeparam>
        /// <param name="seconds"> ポーズ時間を除いて待機する秒数。 </param>
        /// <param name="token"> 待機を中断するためのトークン。 </param>
        /// <returns> 待機処理を表すAwaitable。 </returns>
        /// <exception cref="ArgumentException"> TCategoryがinterfaceでない場合。 </exception>
        /// <exception cref="ArgumentOutOfRangeException"> secondsが負の場合。 </exception>
        public static Awaitable WaitForSecondsAsync<TCategory>(
            float seconds,
            CancellationToken token = default)
            where TCategory : IPausable
        {
            CategoryResolver.ValidateOperableCategory(typeof(TCategory), nameof(TCategory));

            return WaitForSecondsCoreAsync(
                static query => query.IsPaused(typeof(TCategory)), seconds, nameof(seconds), token);
        }

        /// <summary>
        ///     条件が成立するまで非同期に待機し、いずれかのカテゴリーがポーズ中は同じフレームで再開しない。
        /// </summary>
        /// <param name="action"> 待機終了条件を返す処理。 </param>
        /// <param name="token"> 待機を中断するためのトークン。 </param>
        /// <returns> 条件成立までの待機処理を表すAwaitable。 </returns>
        public static Awaitable WaitUntilAsync(Func<bool> action, CancellationToken token = default)
        {
            return WaitUntilCoreAsync(static query => query.IsPausedAny, action, token);
        }

        /// <summary>
        ///     条件が成立するまで非同期に待機し、カテゴリーのポーズ中は同じフレームで再開しない。
        /// </summary>
        /// <typeparam name="TCategory"> 対象のカテゴリー。 </typeparam>
        /// <param name="action"> 待機終了条件を返す処理。 </param>
        /// <param name="token"> 待機を中断するためのトークン。 </param>
        /// <returns> 条件成立までの待機処理を表すAwaitable。 </returns>
        /// <exception cref="ArgumentException"> TCategoryがinterfaceでない場合。 </exception>
        /// <exception cref="ArgumentNullException"> actionがnullの場合。 </exception>
        public static Awaitable WaitUntilAsync<TCategory>(
            Func<bool> action,
            CancellationToken token = default)
            where TCategory : IPausable
        {
            CategoryResolver.ValidateOperableCategory(typeof(TCategory), nameof(TCategory));

            return WaitUntilCoreAsync(static query => query.IsPaused(typeof(TCategory)), action, token);
        }

        /// <summary>
        ///     いずれかのカテゴリーがポーズ中の時間を除外して待機した後にGameObjectを破棄する。
        /// </summary>
        /// <remarks> 戻り値を待機しない場合も破棄処理は進行する。 </remarks>
        /// <param name="obj"> 待機後に破棄するGameObject。 </param>
        /// <param name="seconds"> ポーズ時間を除いて待機する秒数。 </param>
        /// <param name="token"> 待機を中断するためのトークン。 </param>
        /// <returns> 破棄までの待機を表すAwaitable。 </returns>
        /// <exception cref="ArgumentNullException"> objがnullの場合。 </exception>
        /// <exception cref="ArgumentOutOfRangeException"> secondsが負の場合。 </exception>
        public static Awaitable DestroyAsync(GameObject obj, float seconds, CancellationToken token = default)
        {
            ValidateDestroyArguments(obj, seconds);

            return DestroyAfterDelayCoreAsync(static query => query.IsPausedAny, obj, seconds, token);
        }

        /// <summary>
        ///     カテゴリーのポーズ時間を除外して待機した後にGameObjectを破棄する。
        /// </summary>
        /// <remarks> 戻り値を待機しない場合も破棄処理は進行する。 </remarks>
        /// <typeparam name="TCategory"> 対象のカテゴリー。 </typeparam>
        /// <param name="obj"> 待機後に破棄するGameObject。 </param>
        /// <param name="seconds"> ポーズ時間を除いて待機する秒数。 </param>
        /// <param name="token"> 待機を中断するためのトークン。 </param>
        /// <returns> 破棄までの待機を表すAwaitable。 </returns>
        /// <exception cref="ArgumentException"> TCategoryがinterfaceでない場合。 </exception>
        /// <exception cref="ArgumentNullException"> objがnullの場合。 </exception>
        /// <exception cref="ArgumentOutOfRangeException"> secondsが負の場合。 </exception>
        public static Awaitable DestroyAsync<TCategory>(
            GameObject obj,
            float seconds,
            CancellationToken token = default)
            where TCategory : IPausable
        {
            ValidateDestroyArguments(obj, seconds);
            CategoryResolver.ValidateOperableCategory(typeof(TCategory), nameof(TCategory));

            return DestroyAfterDelayCoreAsync(
                static query => query.IsPaused(typeof(TCategory)), obj, seconds, token);
        }

        /// <summary>
        ///     いずれかのカテゴリーがポーズ中の時間を除外して待機した後に処理を実行する。
        /// </summary>
        /// <remarks> 戻り値を待機しない場合も指定処理は進行する。 </remarks>
        /// <param name="action"> 待機後に実行する処理。 </param>
        /// <param name="seconds"> ポーズ時間を除いて待機する秒数。 </param>
        /// <param name="token"> 待機を中断するためのトークン。 </param>
        /// <returns> 実行までの待機を表すAwaitable。 </returns>
        /// <exception cref="ArgumentNullException"> actionがnullの場合。 </exception>
        /// <exception cref="ArgumentOutOfRangeException"> secondsが負の場合。 </exception>
        public static Awaitable InvokeAsync(Action action, float seconds, CancellationToken token = default)
        {
            ValidateInvokeArguments(action, seconds);

            return InvokeAfterDelayCoreAsync(static query => query.IsPausedAny, action, seconds, token);
        }

        /// <summary>
        ///     カテゴリーのポーズ時間を除外して待機した後に処理を実行する。
        /// </summary>
        /// <remarks> 戻り値を待機しない場合も指定処理は進行する。 </remarks>
        /// <typeparam name="TCategory"> 対象のカテゴリー。 </typeparam>
        /// <param name="action"> 待機後に実行する処理。 </param>
        /// <param name="seconds"> ポーズ時間を除いて待機する秒数。 </param>
        /// <param name="token"> 待機を中断するためのトークン。 </param>
        /// <returns> 実行までの待機を表すAwaitable。 </returns>
        /// <exception cref="ArgumentException"> TCategoryがinterfaceでない場合。 </exception>
        /// <exception cref="ArgumentNullException"> actionがnullの場合。 </exception>
        /// <exception cref="ArgumentOutOfRangeException"> secondsが負の場合。 </exception>
        public static Awaitable InvokeAsync<TCategory>(
            Action action,
            float seconds,
            CancellationToken token = default)
            where TCategory : IPausable
        {
            ValidateInvokeArguments(action, seconds);
            CategoryResolver.ValidateOperableCategory(typeof(TCategory), nameof(TCategory));

            return InvokeAfterDelayCoreAsync(
                static query => query.IsPaused(typeof(TCategory)), action, seconds, token);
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
        ///     ポーズ状態を考慮して次のフレームまで待機する本体。
        /// </summary>
        /// <param name="isPaused"> 現在ポーズ中かを判定する処理。 </param>
        /// <param name="token"> 待機を中断するためのトークン。 </param>
        /// <returns> 待機処理を表すAwaitable。 </returns>
        /// <remarks>
        ///     **判定だけを差し替える形で、全体版とカテゴリー版が同じ待機処理を共有する。**
        ///     カテゴリーを指定しない版は「いずれかのカテゴリーがポーズ中」を判定に使う。
        /// </remarks>
        private static async Awaitable NextFrameCoreAsync(
            Func<FermataQuery, bool> isPaused,
            CancellationToken token)
        {
            FermataQuery query = EnsureQuery();

            // 呼び出し時点でポーズ中なら待機を1フレーム延長し、フレーム処理の進行を遅らせる。
            if (isPaused(query)) { await Awaitable.NextFrameAsync(token); }

            // 非ポーズ時にも必ず次のPlayerLoopまで制御を戻す。
            await Awaitable.NextFrameAsync(token);
        }

        /// <summary>
        ///     ポーズ時間を除外して指定秒数を待機する本体。
        /// </summary>
        /// <param name="isPaused"> 現在ポーズ中かを判定する処理。 </param>
        /// <param name="seconds"> ポーズ時間を除いて待機する秒数。 </param>
        /// <param name="parameterName"> 公開APIで使用されている引数名。 </param>
        /// <param name="category"> 検証するカテゴリー。全体版ではnull。 </param>
        /// <returns> Unity Coroutineで実行するEnumerator。 </returns>
        /// <remarks>
        ///     **本体をイテレータにすることで、検証も最初のMoveNextまで遅延する。**
        ///     Enumeratorを受け取るだけでは何も起きないという、従来からの挙動を保つ。
        /// </remarks>
        private static IEnumerator WaitForSecondsCore(
            Func<FermataQuery, bool> isPaused,
            float seconds,
            string parameterName,
            Type category = null)
        {
            FermataQuery query = EnsureQuery();

            if (category != null)
            {
                CategoryResolver.ValidateOperableCategory(category, "TCategory");
            }

            ValidateDuration(seconds, parameterName);

            // ポーズ中のdeltaTimeを残り時間へ反映せず、待機時間とTween相当の進行を停止状態へ追従させる。
            while (seconds > 0)
            {
                if (!isPaused(query)) { seconds -= Time.deltaTime; }
                yield return null;
            }
        }

        /// <summary>
        ///     ポーズ時間を除外して指定秒数を非同期に待機する本体。
        /// </summary>
        /// <param name="isPaused"> 現在ポーズ中かを判定する処理。 </param>
        /// <param name="seconds"> ポーズ時間を除いて待機する秒数。 </param>
        /// <param name="parameterName"> 公開APIで使用されている引数名。 </param>
        /// <param name="token"> 待機を中断するためのトークン。 </param>
        /// <returns> 待機処理を表すAwaitable。 </returns>
        private static async Awaitable WaitForSecondsCoreAsync(
            Func<FermataQuery, bool> isPaused,
            float seconds,
            string parameterName,
            CancellationToken token)
        {
            FermataQuery query = EnsureQuery();
            ValidateDuration(seconds, parameterName);

            // ポーズ中のdeltaTimeを残り時間へ反映せず、待機の進行をポーズ状態へ追従させる。
            while (seconds > 0)
            {
                if (!isPaused(query)) { seconds -= Time.deltaTime; }
                await Awaitable.NextFrameAsync(token);
            }
        }

        /// <summary>
        ///     条件が成立するまで非同期に待機する本体。
        /// </summary>
        /// <param name="isPaused"> 現在ポーズ中かを判定する処理。 </param>
        /// <param name="action"> 待機終了条件を返す処理。 </param>
        /// <param name="token"> 待機を中断するためのトークン。 </param>
        /// <returns> 条件成立までの待機処理を表すAwaitable。 </returns>
        private static async Awaitable WaitUntilCoreAsync(
            Func<FermataQuery, bool> isPaused,
            Func<bool> action,
            CancellationToken token)
        {
            FermataQuery query = EnsureQuery();

            // 終了条件を評価できない待機は開始させない。
            if (action == null) { throw new ArgumentNullException(nameof(action)); }

            // 条件は毎フレーム観測し、Tweenなど外部で進む処理の完了へ追従する。
            await SymphonyFramework.Utility.Awaitable.WaitWhile(() => !action.Invoke(), token);

            // 条件成立時点がポーズ中なら、後続処理を同じフレームで再開させない。
            if (isPaused(query)) { await Awaitable.NextFrameAsync(token); }
        }

        /// <summary>
        ///     待機後にGameObjectを破棄する本体。
        /// </summary>
        /// <param name="isPaused"> 現在ポーズ中かを判定する処理。 </param>
        /// <param name="obj"> 破棄するGameObject。 </param>
        /// <param name="durationSeconds"> ポーズ時間を除いて待機する秒数。 </param>
        /// <param name="token"> 待機を中断するためのトークン。 </param>
        /// <returns> 破棄までの待機を表すAwaitable。 </returns>
        private static async Awaitable DestroyAfterDelayCoreAsync(
            Func<FermataQuery, bool> isPaused,
            GameObject obj,
            float durationSeconds,
            CancellationToken token)
        {
            // ポーズ中の経過時間を除外し、解除後に残り時間から破棄待機を再開する。
            await WaitForSecondsCoreAsync(isPaused, durationSeconds, nameof(durationSeconds), token);

            Object.Destroy(obj);
        }

        /// <summary>
        ///     待機後に処理を実行する本体。
        /// </summary>
        /// <param name="isPaused"> 現在ポーズ中かを判定する処理。 </param>
        /// <param name="action"> 実行する処理。 </param>
        /// <param name="durationSeconds"> ポーズ時間を除いて待機する秒数。 </param>
        /// <param name="token"> 待機を中断するためのトークン。 </param>
        /// <returns> 実行までの待機を表すAwaitable。 </returns>
        private static async Awaitable InvokeAfterDelayCoreAsync(
            Func<FermataQuery, bool> isPaused,
            Action action,
            float durationSeconds,
            CancellationToken token)
        {
            // ポーズ中の経過時間を除外し、解除後に残り時間から実行待機を再開する。
            await WaitForSecondsCoreAsync(isPaused, durationSeconds, nameof(durationSeconds), token);

            action.Invoke();
        }

        /// <summary>
        ///     破棄待機の引数を検証する。
        /// </summary>
        /// <param name="obj"> 待機後に破棄するGameObject。 </param>
        /// <param name="durationSeconds"> ポーズ時間を除いて待機する秒数。 </param>
        /// <remarks> **検証は同期部分で行い、呼び出し元のtry/catchへ届くようにする。** </remarks>
        private static void ValidateDestroyArguments(GameObject obj, float durationSeconds)
        {
            EnsureInitialized();

            // 待機完了後に破棄対象を失わないよう、開始前にnullを拒否する。
            if (obj == null) { throw new ArgumentNullException(nameof(obj)); }

            ValidateDuration(durationSeconds, "seconds");
        }

        /// <summary>
        ///     遅延実行の引数を検証する。
        /// </summary>
        /// <param name="action"> 待機後に実行する処理。 </param>
        /// <param name="durationSeconds"> ポーズ時間を除いて待機する秒数。 </param>
        /// <remarks> **検証は同期部分で行い、呼び出し元のtry/catchへ届くようにする。** </remarks>
        private static void ValidateInvokeArguments(Action action, float durationSeconds)
        {
            EnsureInitialized();

            // 待機完了後に実行対象を失わないよう、開始前にnullを拒否する。
            if (action == null) { throw new ArgumentNullException(nameof(action)); }

            ValidateDuration(durationSeconds, "seconds");
        }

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
        ///     待機時間が0以上か検証する。
        /// </summary>
        /// <param name="durationSeconds"> 検証する待機時間。 </param>
        /// <param name="parameterName"> 公開APIで使用されている引数名。 </param>
        private static void ValidateDuration(float durationSeconds, string parameterName)
        {
            // 負の待機時間はループを通らず即時完了するため、呼び出し誤りとして明示する。
            if (durationSeconds < 0)
            {
                throw new ArgumentOutOfRangeException(
                    parameterName,
                    durationSeconds,
                    "待機時間は0秒以上で指定してください。");
            }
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
            _service = new FermataService(state, registry);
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
