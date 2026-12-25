using System.Threading;
using System.Threading.Tasks;

namespace SymphonyFramework.AttaccaModule
{
    /// <summary>
    ///     共有しているTaskを止めずに、呼び出し側の待機だけを中断できるようにする。
    /// </summary>
    internal static class SharedTaskWaiter
    {
        #region 外部向けAPI

        /// <summary>
        ///     Taskの完了を待ち、結果と例外をそのまま受け取る。
        /// </summary>
        /// <param name="task"> 共有しているTask。 </param>
        /// <param name="token"> この待機だけを中断するトークン。 </param>
        /// <returns> 待機処理を表すTask。 </returns>
        internal static async Task WaitAsync(Task task, CancellationToken token)
        {
            await WaitUntilSettledAsync(task, token);
            await task;
        }

        /// <summary>
        ///     Taskが成否を問わず終わるまで待つ。
        /// </summary>
        /// <param name="task"> 共有しているTask。 </param>
        /// <param name="token"> この待機だけを中断するトークン。 </param>
        /// <returns> 待機処理を表すTask。Taskの失敗は伝えない。 </returns>
        internal static async Task WaitUntilSettledAsync(Task task, CancellationToken token)
        {
            if (task.IsCompleted) { return; }

            if (!token.CanBeCanceled)
            {
                await Task.WhenAny(task);
                return;
            }

            TaskCompletionSource<bool> cancellation = new();
            using (token.Register(() => cancellation.TrySetCanceled(token)))
            {
                Task finished = await Task.WhenAny(task, cancellation.Task);
                await (finished == task ? Task.CompletedTask : finished);
            }
        }

        #endregion
    }
}
