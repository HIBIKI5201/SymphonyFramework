using System;
using System.Threading;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Utility
{
    /// <remarks> バックグラウンドスレッドでの実行を提供する。 </remarks>
    public static partial class Awaitable
    {
        #region 外部向けAPI

        /// <summary>
        ///     指定した処理をバックグラウンドスレッドで実行し、完了後にメインスレッドへ戻る。
        /// </summary>
        /// <param name="action"> バックグラウンドスレッドで実行する処理。 </param>
        /// <exception cref="ArgumentNullException">
        ///     <paramref name="action"/>がnullの場合に送出する。
        /// </exception>
        [Obsolete("BackGroundThreadAction は失敗を待機側へ伝えられません。BackgroundThreadActionAsync を使用してください。8.0.0 で削除します。")]
        public static async void BackGroundThreadAction(Action action)
        {
            // 呼び出し誤りとactionの例外の届き方を変えないため、待機可能な版をそのまま待つ。
            await BackgroundThreadActionAsync(action);
        }

        /// <summary>
        ///     指定した処理をバックグラウンドスレッドで実行し、完了後にメインスレッドへ戻る。
        /// </summary>
        /// <param name="action"> バックグラウンドスレッドで実行する処理。 </param>
        /// <returns> バックグラウンド処理とメインスレッド復帰の完了を表すAwaitable。 </returns>
        /// <exception cref="ArgumentNullException">
        ///     <paramref name="action"/>がnullの場合に送出する。
        /// </exception>
        [Obsolete("BackGroundThreadActionAsync は BackgroundThreadActionAsync へ改名しました。8.0.0 で削除します。")]
        public static UnityEngine.Awaitable BackGroundThreadActionAsync(Action action) =>
            BackgroundThreadActionAsync(action);

        /// <summary>
        ///     指定した処理をバックグラウンドスレッドで実行し、完了後にメインスレッドへ戻る。
        /// </summary>
        /// <remarks>
        ///     始まった処理は途中で止まらない。長い処理を途中で止める場合は、
        ///     <see cref="BackgroundThreadActionAsync(Action{CancellationToken}, CancellationToken)"/>を使う。
        /// </remarks>
        /// <param name="action"> バックグラウンドスレッドで実行する処理。 </param>
        /// <param name="token"> 開始前の処理と、完了の通知を中断するためのトークン。 </param>
        /// <returns> バックグラウンド処理とメインスレッド復帰の完了を表すAwaitable。 </returns>
        /// <exception cref="ArgumentNullException">
        ///     <paramref name="action"/>がnullの場合に送出する。
        /// </exception>
        /// <exception cref="OperationCanceledException"> 処理が中断された場合に送出する。 </exception>
        public static async UnityEngine.Awaitable BackgroundThreadActionAsync(
            Action action,
            CancellationToken token = default)
        {
            // 実行先のスレッドを切り替える前に、呼び出し誤りと開始前の中断を通知する。
            if (action == null) { throw new ArgumentNullException(nameof(action)); }

            token.ThrowIfCancellationRequested();

            // Unity APIへ触れない処理だけをバックグラウンドへ移し、終了経路にかかわらずメインへ戻す。
            await UnityEngine.Awaitable.BackgroundThreadAsync();

            try
            {
                // スレッドの切り替えを待つ間に中断された処理は、開始しない。
                token.ThrowIfCancellationRequested();
                action.Invoke();
            }
            finally
            {
                await UnityEngine.Awaitable.MainThreadAsync();
            }

            // 実行中に中断された場合は、結果を使う後続へ進ませない。
            token.ThrowIfCancellationRequested();

            // 完了を開発環境のログへ残し、処理の追跡に使えるようにする。
            Logger.LogDirectForDebug($"{action.Method} is done");
        }

        /// <summary>
        ///     中断を確認できる処理をバックグラウンドスレッドで実行し、完了後にメインスレッドへ戻る。
        /// </summary>
        /// <param name="action"> バックグラウンドスレッドで実行する処理。渡されたトークンで中断を確認する。 </param>
        /// <param name="token"> 処理を中断するためのトークン。 </param>
        /// <returns> バックグラウンド処理とメインスレッド復帰の完了を表すAwaitable。 </returns>
        /// <exception cref="ArgumentNullException">
        ///     <paramref name="action"/>がnullの場合に送出する。
        /// </exception>
        /// <exception cref="OperationCanceledException"> 処理が中断された場合に送出する。 </exception>
        public static UnityEngine.Awaitable BackgroundThreadActionAsync(
            Action<CancellationToken> action,
            CancellationToken token)
        {
            // 呼び出し誤りを、処理を包む前に通知する。
            if (action == null) { throw new ArgumentNullException(nameof(action)); }

            return BackgroundThreadActionAsync(() => action.Invoke(token), token);
        }

        #endregion
    }
}
