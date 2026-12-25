using System;
using System.Collections;
using System.Threading;

using UnityEngine;
using Object = UnityEngine.Object;

namespace SymphonyFramework.FermataModule
{
    /// <remarks>
    ///     ポーズに追従する待機と遅延処理をまとめる。
    ///     カテゴリーを指定しない版は「いずれかのカテゴリーがポーズ中」を判定に使う。
    /// </remarks>
    public static partial class Fermata
    {
        #region 外部向けAPI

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
        ///     条件が成立するまで非同期に待機し、いずれかのカテゴリーがポーズ中なら解除されるまで再開しない。
        /// </summary>
        /// <param name="action"> 待機終了条件を返す処理。 </param>
        /// <param name="token"> 待機を中断するためのトークン。 </param>
        /// <returns> 条件成立までの待機処理を表すAwaitable。 </returns>
        public static Awaitable WaitUntilAsync(Func<bool> action, CancellationToken token = default)
        {
            return WaitUntilCoreAsync(static query => query.IsPausedAny, action, token);
        }

        /// <summary>
        ///     条件が成立するまで非同期に待機し、カテゴリーがポーズ中なら解除されるまで再開しない。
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

        #endregion

        #region 内部処理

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

            // ポーズが何フレーム続いても、解除されるまで呼び出し元のフレーム処理を進めない。
            while (isPaused(query)) { await Awaitable.NextFrameAsync(token); }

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

            // 条件成立時点がポーズ中なら、解除されるまで後続処理を再開させない。
            while (isPaused(query)) { await Awaitable.NextFrameAsync(token); }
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

        #endregion
    }
}
