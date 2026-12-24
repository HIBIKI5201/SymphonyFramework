using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;

namespace SymphonyFramework.Utility
{
    /// <summary>
    ///     プールへ戻さず、何度でも、何箇所からでも待てる完了状態。
    /// </summary>
    /// <typeparam name="T"> 結果の型。 </typeparam>
    internal sealed class SymphonyTaskPromise<T> : ISymphonyTaskSource<T>
    {
        #region 内部処理

        private readonly object _gate = new();
        private List<Action> _continuations;
        private ExceptionDispatchInfo _exception;
        private T _result;
        private bool _isCompleted;

        /// <summary> 成功で完了させる。 </summary>
        /// <param name="result"> 処理の結果。 </param>
        /// <returns> この呼び出しで完了したならtrue。既に完了していたならfalse。 </returns>
        internal bool TrySetResult(T result) => TryComplete(result, null);

        /// <summary> 例外で完了させる。<see cref="OperationCanceledException" />はキャンセルを表す。 </summary>
        /// <param name="exception"> 通知する例外。 </param>
        /// <returns> この呼び出しで完了したならtrue。既に完了していたならfalse。 </returns>
        internal bool TrySetException(Exception exception) =>
            TryComplete(default, ExceptionDispatchInfo.Capture(exception));

        /// <inheritdoc />
        public bool IsCompleted(short token)
        {
            lock (_gate) { return _isCompleted; }
        }

        /// <inheritdoc />
        public void OnCompleted(Action continuation, short token)
        {
            lock (_gate)
            {
                if (!_isCompleted)
                {
                    _continuations ??= new List<Action>(1);
                    _continuations.Add(continuation);
                    return;
                }
            }

            // 確認と登録の間に完了していた場合は、登録しても呼ばれないためここで続ける。
            continuation.Invoke();
        }

        /// <inheritdoc />
        public T GetResult(short token)
        {
            if (!IsCompleted(token))
            {
                throw new InvalidOperationException("SymphonyTaskが完了する前に結果を取り出すことはできません。");
            }

            _exception?.Throw();
            return _result;
        }

        /// <inheritdoc />
        void ISymphonyTaskSource.GetResult(short token) => GetResult(token);

        /// <summary> 完了を1度だけ受け付け、待っている処理をすべて続ける。 </summary>
        /// <param name="result"> 処理の結果。 </param>
        /// <param name="exception"> 失敗またはキャンセルの例外。成功ならnull。 </param>
        /// <returns> この呼び出しで完了したならtrue。 </returns>
        private bool TryComplete(T result, ExceptionDispatchInfo exception)
        {
            List<Action> continuations;

            lock (_gate)
            {
                if (_isCompleted) { return false; }

                _result = result;
                _exception = exception;
                _isCompleted = true;
                continuations = _continuations;
                _continuations = null;
            }

            if (continuations == null) { return true; }

            // 続きの処理が別のタスクを触っても固まらないよう、ロックの外で呼ぶ。
            foreach (Action continuation in continuations)
            {
                continuation.Invoke();
            }

            return true;
        }

        #endregion
    }
}
