using System;
using System.Collections.Generic;
using System.Threading;

using NUnit.Framework;

using SymphonyFramework.Utility;

namespace SymphonyFramework.Tests
{
    /// <summary> 戻り値がSymphonyTaskのasyncメソッドの実行と、状態の再利用を検証する。 </summary>
    public sealed class SymphonyTaskMethodBuilderTests
    {
        /// <summary> 中断を繰り返しても、ローカル変数と結果が保たれる。 </summary>
        [Test]
        public void AsyncMethod_MultipleSuspensions_KeepsLocals()
        {
            SymphonyTaskCompletionSource<int>[] gates = { new(), new(), new() };
            SymphonyTask<int> sum = SumAsync(gates);

            for (int i = 0; i < gates.Length; i++)
            {
                Assert.That(sum.IsCompleted, Is.False);
                gates[i].TrySetResult(i + 1);
            }

            Assert.That(sum.GetAwaiter().GetResult(), Is.EqualTo(6));
        }

        /// <summary> 例外は、中断の前後どちらでも呼び出し時ではなく回収時に通知する。 </summary>
        [Test]
        public void AsyncMethod_Throws_ReportsOnGetResult()
        {
            SymphonyTaskCompletionSource gate = new();
            SymphonyTask before = ThrowAfterAsync(SymphonyTask.Completed);
            SymphonyTask after = ThrowAfterAsync(gate.Task);
            gate.TrySetResult();

            Assert.Throws<FormatException>(() => before.GetAwaiter().GetResult());
            Assert.Throws<FormatException>(() => after.GetAwaiter().GetResult());
        }

        /// <summary> 回収済みの状態を再利用しても、前の利用者の結果や例外が混ざらない。 </summary>
        [Test]
        public void AsyncMethod_ReusedState_DoesNotLeakPreviousOutcome()
        {
            for (int i = 0; i < 10; i++)
            {
                SymphonyTaskCompletionSource<int> gate = new();
                SymphonyTask<int> task = SumAsync(new[] { gate });

                if (i % 2 == 0) { gate.TrySetException(new FormatException()); }
                else { gate.TrySetResult(i); }

                if (i % 2 == 0) { Assert.Throws<FormatException>(() => task.GetAwaiter().GetResult()); }
                else { Assert.That(task.GetAwaiter().GetResult(), Is.EqualTo(i)); }
            }
        }

        /// <summary> 回収の途中で同じメソッドを呼び直しても、状態が壊れない。 </summary>
        [Test]
        public void AsyncMethod_ReentrantReuse_KeepsEachResult()
        {
            List<int> results = new();
            SymphonyTaskCompletionSource<int> gate = new();
            RestartAsync(gate.Task, 5, results).Forget();

            gate.TrySetResult(7);

            Assert.That(results, Is.EqualTo(new[] { 7, 7, 7, 7, 7 }));
        }

        /// <summary> 別スレッドで完了しても、結果を取り違えず完了の通知も失わない。 </summary>
        [Test]
        public void AsyncMethod_CompletedOnOtherThreads_DeliversEveryResult()
        {
            const int count = 2000;
            int sum = 0;
            using CountdownEvent remaining = new(count);

            for (int i = 0; i < count; i++)
            {
                SymphonyTaskCompletionSource<int> gate = new();
                int value = i;
                ThreadPool.QueueUserWorkItem(_ => gate.TrySetResult(value));
                AccumulateAsync(SumAsync(new[] { gate })).Forget();
            }

            Assert.That(remaining.Wait(TimeSpan.FromSeconds(10)), Is.True);
            Assert.That(sum, Is.EqualTo(count * (count - 1) / 2));

            async SymphonyTask AccumulateAsync(SymphonyTask<int> task)
            {
                Interlocked.Add(ref sum, await task);
                remaining.Signal();
            }
        }

        /// <summary> 渡された全件を順に待って合計する。 </summary>
        /// <param name="gates"> 待つ対象。 </param>
        /// <returns> 合計。 </returns>
        private static async SymphonyTask<int> SumAsync(SymphonyTaskCompletionSource<int>[] gates)
        {
            int sum = 0;

            foreach (SymphonyTaskCompletionSource<int> gate in gates)
            {
                sum += await gate.Task;
            }

            return sum;
        }

        /// <summary> 渡されたタスクの後に失敗する。 </summary>
        /// <param name="task"> 先に待つタスク。 </param>
        /// <returns> 失敗で終わるタスク。 </returns>
        private static async SymphonyTask ThrowAfterAsync(SymphonyTask task)
        {
            await task;
            throw new FormatException();
        }

        /// <summary> 結果を記録し、残りの回数だけ自分を呼び直す。 </summary>
        /// <param name="task"> 待つタスク。 </param>
        /// <param name="remaining"> 残りの回数。 </param>
        /// <param name="results"> 記録先。 </param>
        /// <returns> 最後の呼び出しまで終わると完了するタスク。 </returns>
        private static async SymphonyTask RestartAsync(SymphonyTask<int> task, int remaining, List<int> results)
        {
            results.Add(await task);

            if (remaining > 1) { await RestartAsync(task, remaining - 1, results); }
        }
    }
}
