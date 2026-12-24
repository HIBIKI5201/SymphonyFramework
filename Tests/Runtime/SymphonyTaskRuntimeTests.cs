using System.Collections;
using System.Threading;

using NUnit.Framework;

using SymphonyFramework.Utility;

using UnityEngine;
using UnityEngine.TestTools;

namespace SymphonyFramework.Tests
{
    /// <summary> フレームの進行を挟むSymphonyTaskの挙動を検証する。 </summary>
    public sealed class SymphonyTaskRuntimeTests
    {
        /// <summary> UnityのAwaitableを中で待つと、フレームが進んだ後にメインスレッドで続く。 </summary>
        [UnityTest]
        public IEnumerator AsyncMethod_AwaitsNextFrame_ResumesOnMainThread()
        {
            int threadId = Thread.CurrentThread.ManagedThreadId;
            SymphonyTask<int> task = NextFrameAsync(CancellationToken.None);

            Assert.That(task.IsCompleted, Is.False);
            yield return new WaitUntil(() => task.IsCompleted);

            Assert.That(task.GetAwaiter().GetResult(), Is.EqualTo(threadId));
        }

        /// <summary> 待っている間のキャンセルが、例外として届く。 </summary>
        [UnityTest]
        public IEnumerator AsyncMethod_CanceledWhileWaiting_Throws()
        {
            using CancellationTokenSource source = new();
            SymphonyTask<int> task = NextFrameAsync(source.Token);
            source.Cancel();

            yield return new WaitUntil(() => task.IsCompleted);

            Assert.Catch<System.OperationCanceledException>(() => task.GetAwaiter().GetResult());
        }

        /// <summary> 1フレーム待ち、続いたスレッドの番号を返す。 </summary>
        /// <param name="token"> 待機を止めるトークン。 </param>
        /// <returns> 続いたスレッドの番号。 </returns>
        private static async SymphonyTask<int> NextFrameAsync(CancellationToken token)
        {
            await UnityEngine.Awaitable.NextFrameAsync(token);
            return Thread.CurrentThread.ManagedThreadId;
        }
    }
}
