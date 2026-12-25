using System;
using System.Threading;
using System.Threading.Tasks;

namespace SymphonyFramework.ManuscriptModule
{
    /// <summary>
    ///     同じ型の読み込みを待つ複数の呼び出しで、1回の読み込みを共有する。
    /// </summary>
    /// <remarks>
    ///     呼び出しごとの中断は、その呼び出しの待機だけを終える。
    ///     待つ呼び出しが無くなった時点で、読み込み自体を中断する。
    /// </remarks>
    internal sealed class LoadOperation
    {
        #region 外部向けAPI

        /// <summary> 読み込み自体を中断するトークン。待つ呼び出しが無くなると中断される。 </summary>
        public CancellationToken Token => _cancellation.Token;

        /// <summary>
        ///     この読み込みを待つ呼び出しとして加わる。
        /// </summary>
        /// <returns> 加われた場合はtrue。待つ呼び出しが無くなって中断した後はfalse。 </returns>
        public bool TryJoin()
        {
            lock (_lock)
            {
                // 中断を決めた読み込みへ後から加わると、中断していない呼び出しまで失敗するため拒否する。
                if (_isAbandoned) { return false; }

                _waiterCount++;
                return true;
            }
        }

        /// <summary>
        ///     読み込みの完了か、この呼び出しの中断を待つ。
        /// </summary>
        /// <remarks> <see cref="TryJoin"/>に成功した呼び出しごとに1回だけ呼ぶ。 </remarks>
        /// <param name="token"> この呼び出しの待機だけを中断するトークン。 </param>
        /// <returns> 読み込みの結果。 </returns>
        public Task<LoadResult<Content>> WaitAsync(CancellationToken token)
        {
            // 完了済みか、中断できない呼び出しでは、待機用の状態を作らず同じTaskを返す。
            return _completion.Task.IsCompleted || !token.CanBeCanceled
                ? _completion.Task
                : WaitCancelableAsync(token);
        }

        /// <summary>
        ///     読み込みの成功を、待っている全ての呼び出しへ伝える。
        /// </summary>
        /// <param name="result"> 読み込みの結果。 </param>
        public void Complete(LoadResult<Content> result) => _completion.TrySetResult(result);

        /// <summary>
        ///     読み込みの失敗か中断を、待っている全ての呼び出しへ伝える。
        /// </summary>
        /// <param name="exception"> 失敗の原因。 </param>
        public void Fail(Exception exception)
        {
            // 中断は失敗と区別できる状態のまま伝える。
            if (exception is OperationCanceledException)
            {
                _completion.TrySetCanceled();
                return;
            }

            _completion.TrySetException(exception);

            // 全ての呼び出しが待機をやめた後の失敗を、未観測の例外として残さない。
            _ = _completion.Task.Exception;
        }

        #endregion

        #region 内部処理

        private readonly object _lock = new();
        private readonly TaskCompletionSource<LoadResult<Content>> _completion = new();

        // タイマーも連結先も持たず、中断と競合して破棄する危険の方が大きいため、Disposeしない。
        private readonly CancellationTokenSource _cancellation = new();

        private int _waiterCount;
        private bool _isAbandoned;

        /// <summary>
        ///     読み込みの完了とこの呼び出しの中断のうち、先に起きた方で待機を終える。
        /// </summary>
        /// <param name="token"> この呼び出しの待機だけを中断するトークン。 </param>
        /// <returns> 読み込みの結果。 </returns>
        private async Task<LoadResult<Content>> WaitCancelableAsync(CancellationToken token)
        {
            TaskCompletionSource<bool> canceled = new();
            using (token.Register(() => canceled.TrySetResult(true)))
            {
                Task finished = await Task.WhenAny(_completion.Task, canceled.Task);

                // 中断が先なら、共有している読み込みから抜けて、この呼び出しだけを中断する。
                if (finished != _completion.Task)
                {
                    Leave();
                    throw new OperationCanceledException(token);
                }
            }

            return await _completion.Task;
        }

        /// <summary>
        ///     待つ呼び出しから抜け、最後の1つだった場合は読み込みを中断する。
        /// </summary>
        private void Leave()
        {
            lock (_lock)
            {
                _waiterCount--;

                // 他の呼び出しが待っている間は、読み込みを続ける。
                if (_waiterCount > 0) { return; }

                _isAbandoned = true;
            }

            // 中断の通知はローダーの処理へ続くため、ロックの外で行う。
            _cancellation.Cancel();
        }

        #endregion
    }
}
