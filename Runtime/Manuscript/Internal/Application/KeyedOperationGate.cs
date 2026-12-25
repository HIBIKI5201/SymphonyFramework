using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace SymphonyFramework.ManuscriptModule
{
    /// <summary>
    ///     セーブデータ型ごとに、保存先への操作を1つずつ順番に通す。
    /// </summary>
    /// <remarks>
    ///     空いていれば待たずに同期で通すため、同期で完了するローダーの操作は同期のまま完了する。
    ///     WebGLはスレッドプールを使えないため、待機の再開にスレッドプールを使う<see cref="SemaphoreSlim"/>は使わない。
    /// </remarks>
    internal sealed class KeyedOperationGate
    {
        #region 外部向けAPI

        /// <summary>
        ///     指定型の操作の順番を待つ。
        /// </summary>
        /// <param name="dataType"> 操作するセーブデータ型。 </param>
        /// <param name="token"> 待機を中断するためのトークン。 </param>
        /// <returns> 破棄すると次の操作へ順番を渡すハンドル。 </returns>
        public Task<Releaser> EnterAsync(Type dataType, CancellationToken token)
        {
            // 開始前に中断された操作は、順番待ちへ加えない。
            if (token.IsCancellationRequested) { return Task.FromCanceled<Releaser>(token); }

            TaskCompletionSource<bool> waiter;
            lock (_lock)
            {
                // 実行中の操作が無ければ、実行中であることだけを記録して同期で通す。
                if (!_waiters.TryGetValue(dataType, out Queue<TaskCompletionSource<bool>> queue))
                {
                    _waiters.Add(dataType, new Queue<TaskCompletionSource<bool>>());
                    return Task.FromResult(new Releaser(this, dataType));
                }

                waiter = new TaskCompletionSource<bool>();
                queue.Enqueue(waiter);
            }

            return WaitTurnAsync(dataType, waiter, token);
        }

        /// <summary>
        ///     操作の順番を、破棄時に次へ渡す。
        /// </summary>
        internal readonly struct Releaser : IDisposable
        {
            #region 外部向けAPI

            /// <summary>
            ///     順番を渡す先を指定して生成する。
            /// </summary>
            /// <param name="gate"> 順番を管理するゲート。 </param>
            /// <param name="dataType"> 操作したセーブデータ型。 </param>
            public Releaser(KeyedOperationGate gate, Type dataType)
            {
                // 破棄時に同じ型の次の操作を選べるよう、ゲートと型を保持する。
                _gate = gate;
                _dataType = dataType;
            }

            /// <summary>
            ///     次の操作へ順番を渡す。
            /// </summary>
            public void Dispose() => _gate?.Release(_dataType);

            #endregion

            #region 内部処理

            private readonly KeyedOperationGate _gate;
            private readonly Type _dataType;

            #endregion
        }

        #endregion

        #region 内部処理

        private readonly object _lock = new();

        /// <summary> 実行中の操作がある型と、その後ろで待つ操作。 </summary>
        private readonly Dictionary<Type, Queue<TaskCompletionSource<bool>>> _waiters = new();

        /// <summary>
        ///     順番が来るか、中断されるまで待つ。
        /// </summary>
        /// <param name="dataType"> 操作するセーブデータ型。 </param>
        /// <param name="waiter"> 順番待ちに加えた待機。 </param>
        /// <param name="token"> 待機を中断するためのトークン。 </param>
        /// <returns> 破棄すると次の操作へ順番を渡すハンドル。 </returns>
        private async Task<Releaser> WaitTurnAsync(
            Type dataType,
            TaskCompletionSource<bool> waiter,
            CancellationToken token)
        {
            // 中断した待機は列に残し、順番を渡す側が読み飛ばす。
            using (token.Register(() => waiter.TrySetCanceled(token)))
            {
                await waiter.Task;
            }

            return new Releaser(this, dataType);
        }

        /// <summary>
        ///     待っている次の操作へ順番を渡す。
        /// </summary>
        /// <param name="dataType"> 操作が終わったセーブデータ型。 </param>
        private void Release(Type dataType)
        {
            while (true)
            {
                TaskCompletionSource<bool> next;
                lock (_lock)
                {
                    Queue<TaskCompletionSource<bool>> queue = _waiters[dataType];

                    // 待つ操作が無ければ、次の操作を同期で通せる状態へ戻す。
                    if (queue.Count <= 0)
                    {
                        _waiters.Remove(dataType);
                        return;
                    }

                    next = queue.Dequeue();
                }

                // 待機の再開は利用側の処理へ続くため、ロックの外で行う。中断済みの待機は読み飛ばす。
                if (next.TrySetResult(true)) { return; }
            }
        }

        #endregion
    }
}
