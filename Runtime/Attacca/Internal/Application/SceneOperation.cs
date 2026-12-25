using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace SymphonyFramework.AttaccaModule
{
    /// <summary>
    ///     1つのシーンに対する進行中のロードまたはアンロードを、複数の呼び出し側で共有する。
    /// </summary>
    /// <remarks>
    ///     Unityのシーン処理は途中で止められない。そのため、キャンセルは呼び出し側の待機だけを解く。
    ///     待つ呼び出し側がいなくなった処理は見捨てられ、実行側が完了後に片付ける。
    /// </remarks>
    internal sealed class SceneOperation : IProgress<float>
    {
        #region 外部向けAPI

        /// <summary> 他の追跡シーンの整理まで行うSingle相当のロードかどうか。 </summary>
        internal bool IsSingle { get; }

        /// <summary> 待つ呼び出し側がいなくなり、結果を片付けることが決まったかどうか。 </summary>
        internal bool IsAbandoned => _abandonment.IsCancellationRequested;

        /// <summary> 見捨てられたときにキャンセルされるトークン。 </summary>
        internal CancellationToken AbandonmentToken => _abandonment.Token;

        /// <summary> 処理の完了を表すTask。 </summary>
        internal Task Completion => _completion.Task;

        /// <summary>
        ///     処理の種類を指定して生成する。
        /// </summary>
        /// <param name="isSingle"> Single相当のロードの場合はtrue。 </param>
        internal SceneOperation(bool isSingle = false)
        {
            IsSingle = isSingle;
        }

        /// <summary>
        ///     処理の完了を待つ呼び出し側として加わる。
        /// </summary>
        /// <param name="progress"> 待っている間だけ進捗を受け取る通知先。 </param>
        /// <param name="token"> この待機だけを中断するトークン。 </param>
        /// <returns> 処理の結果。 </returns>
        internal async Task<bool> WaitAsync(IProgress<float> progress, CancellationToken token)
        {
            _waiterCount++;
            if (progress != null) { _progresses.Add(progress); }

            try
            {
                await SharedTaskWaiter.WaitAsync(_completion.Task, token);
                return await _completion.Task;
            }
            finally
            {
                if (progress != null) { _progresses.Remove(progress); }

                _waiterCount--;
                if (_waiterCount == 0 && !_isCommitted && !_completion.Task.IsCompleted) { _abandonment.Cancel(); }
            }
        }

        /// <summary>
        ///     引き返せない段階へ入ったことを記録し、以後は待つ側がいなくても最後まで進める。
        /// </summary>
        internal void Commit() => _isCommitted = true;

        /// <summary>
        ///     待っている全員へ進捗を伝える。
        /// </summary>
        /// <param name="value"> 0から1の進捗。 </param>
        public void Report(float value)
        {
            // 通知先が待機をやめて一覧が縮んでも、範囲外を参照しない。
            for (int i = _progresses.Count - 1; 0 <= i; i--)
            {
                if (i < _progresses.Count) { _progresses[i].Report(value); }
            }
        }

        /// <summary>
        ///     結果を確定して、待っている全員へ伝える。
        /// </summary>
        /// <param name="result"> 処理の結果。 </param>
        internal void Complete(bool result) => _completion.TrySetResult(result);

        /// <summary>
        ///     失敗を確定して、待っている全員へ例外を伝える。
        /// </summary>
        /// <param name="exception"> 処理が投げた例外。 </param>
        internal void Fail(Exception exception)
        {
            if (exception is OperationCanceledException canceled)
            {
                _completion.TrySetCanceled(canceled.CancellationToken);
                return;
            }

            _completion.TrySetException(exception);
        }

        #endregion

        #region 内部処理

        private readonly TaskCompletionSource<bool> _completion = new();
        private readonly CancellationTokenSource _abandonment = new();
        private readonly List<IProgress<float>> _progresses = new();

        private int _waiterCount;
        private bool _isCommitted;

        #endregion
    }
}
