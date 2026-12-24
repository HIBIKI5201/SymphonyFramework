using System;
using System.Threading;

namespace SymphonyFramework.Utility
{
    /// <summary>
    ///     コールバックやイベントの完了を<see cref="SymphonyTask" />として渡す。
    /// </summary>
    /// <remarks>
    ///     <see cref="Task" />は何度でも、何箇所からでも待てる。待っている処理は、完了させたスレッドでそのまま続く。
    /// </remarks>
    public sealed class SymphonyTaskCompletionSource
    {
        #region 外部向けAPI

        /// <summary> このインスタンスの完了を待つタスク。 </summary>
        public SymphonyTask Task => new(_promise, 0);

        /// <summary> 成功で完了させる。 </summary>
        /// <returns> この呼び出しで完了したならtrue。既に完了していたならfalse。 </returns>
        public bool TrySetResult() => _promise.TrySetResult(true);

        /// <summary> 失敗で完了させる。 </summary>
        /// <param name="exception"> 待っている側へ通知する例外。 </param>
        /// <returns> この呼び出しで完了したならtrue。既に完了していたならfalse。 </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="exception" />がnullの場合。 </exception>
        public bool TrySetException(Exception exception)
        {
            if (exception == null) { throw new ArgumentNullException(nameof(exception)); }

            return _promise.TrySetException(exception);
        }

        /// <summary> キャンセルで完了させる。 </summary>
        /// <param name="token"> 原因になったトークン。 </param>
        /// <returns> この呼び出しで完了したならtrue。既に完了していたならfalse。 </returns>
        public bool TrySetCanceled(CancellationToken token = default) =>
            _promise.TrySetException(new OperationCanceledException(token));

        #endregion

        #region 内部処理

        private readonly SymphonyTaskPromise<bool> _promise = new();

        #endregion
    }

    /// <summary>
    ///     コールバックやイベントの完了を<see cref="SymphonyTask{T}" />として渡す。
    /// </summary>
    /// <remarks>
    ///     <see cref="Task" />は何度でも、何箇所からでも待てる。待っている処理は、完了させたスレッドでそのまま続く。
    /// </remarks>
    /// <typeparam name="T"> 結果の型。 </typeparam>
    public sealed class SymphonyTaskCompletionSource<T>
    {
        #region 外部向けAPI

        /// <summary> このインスタンスの完了を待つタスク。 </summary>
        public SymphonyTask<T> Task => new(_promise, 0);

        /// <summary> 成功で完了させる。 </summary>
        /// <param name="result"> 処理の結果。 </param>
        /// <returns> この呼び出しで完了したならtrue。既に完了していたならfalse。 </returns>
        public bool TrySetResult(T result) => _promise.TrySetResult(result);

        /// <summary> 失敗で完了させる。 </summary>
        /// <param name="exception"> 待っている側へ通知する例外。 </param>
        /// <returns> この呼び出しで完了したならtrue。既に完了していたならfalse。 </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="exception" />がnullの場合。 </exception>
        public bool TrySetException(Exception exception)
        {
            if (exception == null) { throw new ArgumentNullException(nameof(exception)); }

            return _promise.TrySetException(exception);
        }

        /// <summary> キャンセルで完了させる。 </summary>
        /// <param name="token"> 原因になったトークン。 </param>
        /// <returns> この呼び出しで完了したならtrue。既に完了していたならfalse。 </returns>
        public bool TrySetCanceled(CancellationToken token = default) =>
            _promise.TrySetException(new OperationCanceledException(token));

        #endregion

        #region 内部処理

        private readonly SymphonyTaskPromise<T> _promise = new();

        #endregion
    }
}
