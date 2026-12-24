using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using SymphonyFramework.Utility;

using UnityEngine;
using UnityEngine.TestTools;

namespace SymphonyFramework.Tests
{
    /// <summary> SymphonyTaskの生成、変換、合成を検証する。 </summary>
    public sealed class SymphonyTaskTests
    {
        /// <summary> 完了済みのタスクは何度でも結果を取り出せる。 </summary>
        [Test]
        public void FromResult_AwaitedTwice_ReturnsSameResult()
        {
            SymphonyTask<int> task = SymphonyTask.FromResult(3);

            Assert.That(task.IsCompleted, Is.True);
            Assert.That(task.GetAwaiter().GetResult(), Is.EqualTo(3));
            Assert.That(task.GetAwaiter().GetResult(), Is.EqualTo(3));
            Assert.That(SymphonyTask.Completed.IsCompleted, Is.True);
        }

        /// <summary> 失敗とキャンセルは、結果を取り出すときに例外で通知する。 </summary>
        [Test]
        public void FromExceptionAndCanceled_GetResult_Throws()
        {
            using CancellationTokenSource source = new();

            Assert.Throws<FormatException>(
                () => SymphonyTask.FromException(new FormatException()).GetAwaiter().GetResult());

            OperationCanceledException canceled = Assert.Throws<OperationCanceledException>(
                () => SymphonyTask.FromCanceled<int>(source.Token).GetAwaiter().GetResult());
            Assert.That(canceled.CancellationToken, Is.EqualTo(source.Token));
        }

        /// <summary> Preserveしたタスクは、複数箇所から何度でも待てる。 </summary>
        [Test]
        public void Preserve_MultipleAwaiters_AllReceiveResult()
        {
            SymphonyTaskCompletionSource<int> gate = new();
            SymphonyTask<int> shared = AddOneAsync(gate.Task).Preserve();
            SymphonyTask<int> first = AddOneAsync(shared);
            SymphonyTask<int> second = AddOneAsync(shared);

            gate.TrySetResult(1);

            Assert.That(first.GetAwaiter().GetResult(), Is.EqualTo(3));
            Assert.That(second.GetAwaiter().GetResult(), Is.EqualTo(3));
            Assert.That(shared.GetAwaiter().GetResult(), Is.EqualTo(2));
        }

        /// <summary> WhenAllは終わった順ではなく渡した順に結果を返す。 </summary>
        [Test]
        public void WhenAll_CompletedOutOfOrder_ReturnsResultsInInputOrder()
        {
            SymphonyTaskCompletionSource<int> first = new();
            SymphonyTaskCompletionSource<int> second = new();
            SymphonyTask<int[]> all = SymphonyTask.WhenAll(first.Task, second.Task);

            second.TrySetResult(2);
            Assert.That(all.IsCompleted, Is.False);
            first.TrySetResult(1);

            Assert.That(all.GetAwaiter().GetResult(), Is.EqualTo(new[] { 1, 2 }));
        }

        /// <summary> WhenAllは全件の終了を待ち、キャンセルより通常の失敗を優先して通知する。 </summary>
        [Test]
        public void WhenAll_CancellationAndFailure_WaitsForAllAndThrowsFailure()
        {
            SymphonyTaskCompletionSource last = new();
            SymphonyTask all = SymphonyTask.WhenAll(
                SymphonyTask.FromCanceled(),
                SymphonyTask.FromException(new FormatException()),
                last.Task);

            Assert.That(all.IsCompleted, Is.False);
            last.TrySetResult();

            Assert.Throws<FormatException>(() => all.GetAwaiter().GetResult());
        }

        /// <summary> WhenAnyは最初に終わった1件の番号と結果を返す。 </summary>
        [Test]
        public void WhenAny_FirstCompleted_ReturnsIndexAndResult()
        {
            SymphonyTaskCompletionSource<string> first = new();
            SymphonyTaskCompletionSource<string> second = new();
            SymphonyTask<(int Index, string Result)> any = SymphonyTask.WhenAny(first.Task, second.Task);

            second.TrySetResult("b");
            first.TrySetResult("a");

            Assert.That(any.GetAwaiter().GetResult(), Is.EqualTo((1, "b")));
        }

        /// <summary> WhenAnyで選ばれなかった側の失敗は、見落とさないようConsoleへ出る。 </summary>
        [Test]
        public void WhenAny_LoserFails_LogsException()
        {
            SymphonyTaskCompletionSource loser = new();
            SymphonyTask<int> any = SymphonyTask.WhenAny(SymphonyTask.Completed, loser.Task);

            LogAssert.Expect(LogType.Exception, new Regex("loser"));
            loser.TrySetException(new FormatException("loser"));

            Assert.That(any.GetAwaiter().GetResult(), Is.Zero);
        }

        /// <summary> 合成へ渡す配列の誤りは、呼び出した時点で通知する。 </summary>
        [Test]
        public void Combinators_InvalidArguments_ThrowImmediately()
        {
            Assert.Throws<ArgumentNullException>(() => SymphonyTask.WhenAll((SymphonyTask[])null));
            Assert.Throws<ArgumentNullException>(() => SymphonyTask.WhenAny((SymphonyTask[])null));
            Assert.Throws<ArgumentException>(() => SymphonyTask.WhenAny());
            Assert.Throws<ArgumentNullException>(() => SymphonyTask.From((Task)null));
        }

        /// <summary> Forgetは失敗をConsoleへ出し、キャンセルは出さない。 </summary>
        [Test]
        public void Forget_FailureAndCancellation_LogsOnlyFailure()
        {
            SymphonyTask.FromCanceled().Forget();
            LogAssert.NoUnexpectedReceived();

            LogAssert.Expect(LogType.Exception, new Regex("forgotten"));
            SymphonyTask.FromException<int>(new FormatException("forgotten")).Forget();
        }

        /// <summary> TaskとAwaitableへ相互に変換しても、結果と例外が保たれる。 </summary>
        [Test]
        public void Conversions_TaskAndAwaitable_PreserveOutcome()
        {
            Assert.That(SymphonyTask.From(Task.FromResult(4)).GetAwaiter().GetResult(), Is.EqualTo(4));
            Assert.That(SymphonyTask.FromResult(5).AsTask().Result, Is.EqualTo(5));
            Assert.That(SymphonyTask.FromResult(6).AsAwaitable().GetAwaiter().GetResult(), Is.EqualTo(6));
            Assert.That(
                SymphonyTask.From(SymphonyTask.FromResult(7).AsAwaitable()).GetAwaiter().GetResult(),
                Is.EqualTo(7));
            Assert.Throws<FormatException>(
                () => SymphonyTask.From(Task.FromException(new FormatException())).GetAwaiter().GetResult());
        }

        /// <summary> 渡されたタスクの結果へ1を足す。 </summary>
        /// <param name="task"> 待つタスク。 </param>
        /// <returns> 足した結果。 </returns>
        private static async SymphonyTask<int> AddOneAsync(SymphonyTask<int> task) => await task + 1;
    }
}
