using System;

using NUnit.Framework;

using SymphonyFramework.Utility;

namespace SymphonyFramework.Tests
{
    /// <summary> SymphonyTaskCompletionSourceが最初の完了だけを受け付けることを検証する。 </summary>
    public sealed class SymphonyTaskCompletionSourceTests
    {
        /// <summary> 2回目以降の完了は受け付けず、最初の結果を保つ。 </summary>
        [Test]
        public void TrySet_AfterCompletion_ReturnsFalseAndKeepsFirstResult()
        {
            SymphonyTaskCompletionSource<int> source = new();

            Assert.That(source.Task.IsCompleted, Is.False);
            Assert.That(source.TrySetResult(1), Is.True);
            Assert.That(source.TrySetResult(2), Is.False);
            Assert.That(source.TrySetException(new FormatException()), Is.False);
            Assert.That(source.TrySetCanceled(), Is.False);
            Assert.That(source.Task.GetAwaiter().GetResult(), Is.EqualTo(1));
        }

        /// <summary> 失敗とキャンセルは、待っている側すべてへ届く。 </summary>
        [Test]
        public void TrySetExceptionAndCanceled_EveryAwaiter_Receives()
        {
            SymphonyTaskCompletionSource failed = new();
            SymphonyTaskCompletionSource canceled = new();
            failed.TrySetException(new FormatException());
            canceled.TrySetCanceled();

            Assert.Throws<FormatException>(() => failed.Task.GetAwaiter().GetResult());
            Assert.Throws<FormatException>(() => failed.Task.GetAwaiter().GetResult());
            Assert.Throws<OperationCanceledException>(() => canceled.Task.GetAwaiter().GetResult());
        }

        /// <summary> 例外にnullは渡せない。 </summary>
        [Test]
        public void TrySetException_Null_Throws() =>
            Assert.Throws<ArgumentNullException>(() => new SymphonyTaskCompletionSource().TrySetException(null));
    }
}
