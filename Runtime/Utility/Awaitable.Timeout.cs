using System;
using System.Threading;

namespace SymphonyFramework.Utility
{
    /// <remarks> 時間制限付きの待機を提供する。 </remarks>
    public static partial class Awaitable
    {
        #region 外部向けAPI

        /// <summary>
        ///     operation factoryが生成した処理へtimeoutを適用する。
        /// </summary>
        /// <remarks>
        ///     factoryは受け取ったtokenを下位処理へ伝播する。timeoutは協調的であり、
        ///     tokenを無視する処理は強制停止しない。呼び出し側のキャンセルをtimeoutより優先する。
        /// </remarks>
        /// <param name="operationFactory"> linked tokenを受け取り、開始する処理。 </param>
        /// <param name="timeout"> timeoutまでの時間。無期限の場合はTimeout.InfiniteTimeSpan。 </param>
        /// <param name="token"> 呼び出し側の待機を中断するためのトークン。 </param>
        /// <returns> operation factoryが生成した処理の完了を表すAwaitable。 </returns>
        /// <exception cref="ArgumentNullException">
        ///     <paramref name="operationFactory"/>がnullの場合に送出する。
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <paramref name="timeout"/>が負数かつTimeout.InfiniteTimeSpanでない場合に送出する。
        /// </exception>
        /// <exception cref="TimeoutException"> 処理が指定時間内に完了しなかった場合に送出する。 </exception>
        public static UnityEngine.Awaitable WithTimeout(
            Func<CancellationToken, UnityEngine.Awaitable> operationFactory,
            TimeSpan timeout,
            CancellationToken token = default)
        {
            // operationを開始する前に引数を検証し、作成済みAwaitableの消費責任を曖昧にしない。
            ValidateOperationFactory(operationFactory, nameof(operationFactory));
            ValidateTimeout(timeout);
            return WithTimeoutInternalAsync(operationFactory, timeout, token);
        }

        /// <summary>
        ///     operation factoryが生成した結果付き処理へtimeoutを適用する。
        /// </summary>
        /// <remarks>
        ///     factoryは受け取ったtokenを下位処理へ伝播する。timeoutは協調的であり、
        ///     tokenを無視する処理は強制停止しない。呼び出し側のキャンセルをtimeoutより優先する。
        /// </remarks>
        /// <typeparam name="T"> 結果の型。 </typeparam>
        /// <param name="operationFactory"> linked tokenを受け取り、開始する結果付き処理。 </param>
        /// <param name="timeout"> timeoutまでの時間。無期限の場合はTimeout.InfiniteTimeSpan。 </param>
        /// <param name="token"> 呼び出し側の待機を中断するためのトークン。 </param>
        /// <returns> operation factoryが生成した処理の結果。 </returns>
        /// <exception cref="ArgumentNullException">
        ///     <paramref name="operationFactory"/>がnullの場合に送出する。
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <paramref name="timeout"/>が負数かつTimeout.InfiniteTimeSpanでない場合に送出する。
        /// </exception>
        /// <exception cref="TimeoutException"> 処理が指定時間内に完了しなかった場合に送出する。 </exception>
        public static UnityEngine.Awaitable<T> WithTimeout<T>(
            Func<CancellationToken, UnityEngine.Awaitable<T>> operationFactory,
            TimeSpan timeout,
            CancellationToken token = default)
        {
            // operationを開始する前に引数を検証し、作成済みAwaitableの消費責任を曖昧にしない。
            ValidateOperationFactory(operationFactory, nameof(operationFactory));
            ValidateTimeout(timeout);
            return WithTimeoutInternalAsync(operationFactory, timeout, token);
        }

        #endregion

        #region 内部処理

        /// <summary>
        ///     operation factoryがnullでないことを検証する。
        /// </summary>
        /// <typeparam name="TFactory"> factoryのdelegate型。 </typeparam>
        /// <param name="operationFactory"> 検証するfactory。 </param>
        /// <param name="parameterName"> 公開API上の引数名。 </param>
        private static void ValidateOperationFactory<TFactory>(
            TFactory operationFactory,
            string parameterName)
            where TFactory : class
        {
            // factoryが無い状態ではキャンセルトークンを伝播できないため、operation作成前に拒否する。
            if (operationFactory == null) { throw new ArgumentNullException(parameterName); }
        }

        /// <summary>
        ///     timeoutがCancellationTokenSourceで扱える下限以上か検証する。
        /// </summary>
        /// <param name="timeout"> 検証するtimeout。 </param>
        private static void ValidateTimeout(TimeSpan timeout)
        {
            // CancellationTokenSourceが扱える負数は無期限だけのため、それ以外は開始前に拒否する。
            if (timeout < TimeSpan.Zero && timeout != Timeout.InfiniteTimeSpan)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(timeout),
                    timeout,
                    "timeoutには0以上またはTimeout.InfiniteTimeSpanを指定してください。");
            }
        }

        /// <summary>
        ///     結果なしoperationへ協調的timeoutを適用する。
        /// </summary>
        /// <param name="operationFactory"> linked tokenを受け取るoperation factory。 </param>
        /// <param name="timeout"> timeoutまでの時間。 </param>
        /// <param name="token"> 呼び出し側のキャンセルトークン。 </param>
        /// <returns> operationの完了を表すAwaitable。 </returns>
        private static async UnityEngine.Awaitable WithTimeoutInternalAsync(
            Func<CancellationToken, UnityEngine.Awaitable> operationFactory,
            TimeSpan timeout,
            CancellationToken token)
        {
            // factoryを呼ぶ前のキャンセルではoperation自体を開始しない。
            token.ThrowIfCancellationRequested();

            // 呼び出し側とtimeoutの所有権を分離し、どの終了経路でも両sourceを解放する。
            using CancellationTokenSource timeoutSource = new();
            using CancellationTokenSource linkedSource = CancellationTokenSource.CreateLinkedTokenSource(
                token,
                timeoutSource.Token);

            StartTimeout(timeoutSource, timeout);

            // operationにはlinked tokenを渡し、キャンセル原因は呼び出し側優先で変換する。
            try
            {
                await operationFactory.Invoke(linkedSource.Token);
            }
            catch (OperationCanceledException exception)
            {
                ThrowCancellationOrTimeout(token, timeoutSource.Token, exception);
                throw;
            }

            // tokenを無視したoperationがtimeout後に正常終了した場合も、timeout契約を優先する。
            ThrowCancellationOrTimeout(token, timeoutSource.Token, null);
        }

        /// <summary>
        ///     結果付きoperationへ協調的timeoutを適用する。
        /// </summary>
        /// <typeparam name="T"> operationの結果型。 </typeparam>
        /// <param name="operationFactory"> linked tokenを受け取るoperation factory。 </param>
        /// <param name="timeout"> timeoutまでの時間。 </param>
        /// <param name="token"> 呼び出し側のキャンセルトークン。 </param>
        /// <returns> operationの結果。 </returns>
        private static async UnityEngine.Awaitable<T> WithTimeoutInternalAsync<T>(
            Func<CancellationToken, UnityEngine.Awaitable<T>> operationFactory,
            TimeSpan timeout,
            CancellationToken token)
        {
            // factoryを呼ぶ前のキャンセルではoperation自体を開始しない。
            token.ThrowIfCancellationRequested();

            // 呼び出し側とtimeoutの所有権を分離し、どの終了経路でも両sourceを解放する。
            using CancellationTokenSource timeoutSource = new();
            using CancellationTokenSource linkedSource = CancellationTokenSource.CreateLinkedTokenSource(
                token,
                timeoutSource.Token);


            StartTimeout(timeoutSource, timeout);

            T result;

            // operationにはlinked tokenを渡し、キャンセル原因は呼び出し側優先で変換する。
            try
            {
                result = await operationFactory.Invoke(linkedSource.Token);
            }
            catch (OperationCanceledException exception)
            {
                ThrowCancellationOrTimeout(token, timeoutSource.Token, exception);
                throw;
            }

            // tokenを無視したoperationがtimeout後に正常終了した場合も、結果よりtimeout契約を優先する。
            ThrowCancellationOrTimeout(token, timeoutSource.Token, null);
            return result;
        }

        /// <summary>
        ///     CancellationTokenSourceへtimeoutを設定する。
        /// </summary>
        /// <param name="timeoutSource"> timeoutを所有するsource。 </param>
        /// <param name="timeout"> timeoutまでの時間。 </param>
        private static void StartTimeout(
            CancellationTokenSource timeoutSource,
            TimeSpan timeout)
        {
            // 無期限指定ではタイマーを作らず、operation自身の完了か呼び出し側キャンセルだけを待つ。
            if (timeout == Timeout.InfiniteTimeSpan) { return; }

            // 0秒はCancelAfterの遅延を挟まず、operation開始時点からtimeout済みとして扱う。
            if (timeout == TimeSpan.Zero)
            {
                timeoutSource.Cancel();
                return;
            }

            timeoutSource.CancelAfter(timeout);
        }

        /// <summary>
        ///     呼び出し側キャンセルまたはtimeoutを対応する例外として通知する。
        /// </summary>
        /// <param name="callerToken"> 呼び出し側のトークン。 </param>
        /// <param name="timeoutToken"> timeoutを通知するトークン。 </param>
        /// <param name="innerException"> operationが通知したキャンセル例外。 </param>
        private static void ThrowCancellationOrTimeout(
            CancellationToken callerToken,
            CancellationToken timeoutToken,
            OperationCanceledException innerException)
        {
            // 両方が同時に成立した場合は、利用側が明示したキャンセルをtimeoutより優先する。
            if (callerToken.IsCancellationRequested) { throw new OperationCanceledException(callerToken); }

            // 呼び出し側のキャンセルが無くtimeoutだけ成立した場合は、専用例外へ変換する。
            if (timeoutToken.IsCancellationRequested)
            {
                throw new TimeoutException(
                    "非同期処理が指定時間内に完了しませんでした。",
                    innerException);
            }
        }

        #endregion
    }
}
