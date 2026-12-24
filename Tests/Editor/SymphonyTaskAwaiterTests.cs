using System;

using NUnit.Framework;

using SymphonyFramework.Utility;

namespace SymphonyFramework.Tests
{
    /// <summary> 1回だけ待てるという決まりを破った呼び出しが、必ず例外になることを検証する。 </summary>
    public sealed class SymphonyTaskAwaiterTests
    {
        /// <summary> 完了前に結果を取り出すと失敗し、その後の正しい回収は成功する。 </summary>
        [Test]
        public void GetResult_BeforeCompletion_ThrowsWithoutBreakingTask()
        {
            SymphonyTaskCompletionSource<int> gate = new();
            SymphonyTask<int> task = PassAsync(gate.Task);

            Assert.Throws<InvalidOperationException>(() => task.GetAwaiter().GetResult());
            gate.TrySetResult(2);

            Assert.That(task.GetAwaiter().GetResult(), Is.EqualTo(2));
        }

        /// <summary> 状態が次の利用者へ渡った後でも、回収済みのタスクは他人の結果を返さない。 </summary>
        [Test]
        public void GetResult_AfterConsumption_ThrowsEvenIfStateIsReused()
        {
            SymphonyTaskCompletionSource<int> firstGate = new();
            SymphonyTask<int> first = PassAsync(firstGate.Task);
            firstGate.TrySetResult(1);
            first.GetAwaiter().GetResult();

            SymphonyTaskCompletionSource<int> secondGate = new();
            SymphonyTask<int> second = PassAsync(secondGate.Task);
            secondGate.TrySetResult(2);

            Assert.Throws<InvalidOperationException>(() => first.GetAwaiter().GetResult());
            Assert.That(second.GetAwaiter().GetResult(), Is.EqualTo(2));
        }

        /// <summary> 同じタスクへ2つ目の待機を登録すると失敗し、1つ目は続けられる。 </summary>
        [Test]
        public void OnCompleted_SecondContinuation_Throws()
        {
            SymphonyTaskCompletionSource<int> gate = new();
            SymphonyTask<int> task = PassAsync(gate.Task);
            int called = 0;
            task.GetAwaiter().OnCompleted(() => called++);

            Assert.Throws<InvalidOperationException>(() => task.GetAwaiter().OnCompleted(() => called += 10));
            gate.TrySetResult(0);

            Assert.That(called, Is.EqualTo(1));
        }

        /// <summary> 渡されたタスクを待ち、同じ結果を返す。 </summary>
        /// <param name="task"> 待つタスク。 </param>
        /// <returns> 渡されたタスクの結果。 </returns>
        private static async SymphonyTask<int> PassAsync(SymphonyTask<int> task) => await task;
    }
}
