using System;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using SymphonyFramework.AttaccaModule;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     IInitializeAsyncの既定実装が、二重初期化を防ぎ、失敗を完了と取り違えないことを検証する。
    /// </summary>
    public sealed class InitializeAsyncTests
    {
        /// <summary> 実行中に呼び出しても、初期化は1回だけ走る。 </summary>
        [Test]
        public async Task DoInitialize_Concurrent_RunsOnce()
        {
            Initializer initializer = new();
            IInitializeAsync target = initializer;

            Task first = target.DoInitialize();
            Task second = target.DoInitialize();
            Assert.That(target.IsDone, Is.False);
            initializer.Hold.SetResult(true);
            await Task.WhenAll(first, second);

            Assert.That(initializer.CallCount, Is.EqualTo(1));
            Assert.That(target.IsDone, Is.True);
        }

        /// <summary> 失敗とキャンセルは完了とみなさず、もう一度初期化できる。 </summary>
        /// <param name="isCanceled"> 失敗ではなくキャンセルさせる場合はtrue。 </param>
        [TestCase(false)]
        [TestCase(true)]
        public async Task DoInitialize_NotSucceeded_CanRetry(bool isCanceled)
        {
            Initializer initializer = new();
            IInitializeAsync target = initializer;
            if (isCanceled) { initializer.Hold.SetCanceled(); }
            else { initializer.Hold.SetException(new ApplicationException()); }

            Exception failure = null;
            try { await target.DoInitialize(); }
            catch (Exception exception) { failure = exception; }

            Assert.That(failure, isCanceled
                ? Is.InstanceOf<OperationCanceledException>()
                : Is.InstanceOf<ApplicationException>());
            Assert.That(target.IsDone, Is.False);

            initializer.Hold = new TaskCompletionSource<bool>();
            initializer.Hold.SetResult(true);
            await target.DoInitialize();
            Assert.That(initializer.CallCount, Is.EqualTo(2));
            Assert.That(target.IsDone, Is.True);
        }

        /// <summary> トークンを受け取る実装へ、呼び出し側のトークンを渡す。 </summary>
        [Test]
        public async Task DoInitialize_WithToken_PassesTokenToImplementation()
        {
            TokenInitializer initializer = new();
            using CancellationTokenSource source = new();

            await ((IInitializeAsync)initializer).DoInitialize(source.Token);

            Assert.That(initializer.Received, Is.EqualTo(source.Token));
        }

        /// <summary> 結果を渡すまで終わらない初期化。 </summary>
        private sealed class Initializer : IInitializeAsync
        {
            internal TaskCompletionSource<bool> Hold = new();
            internal int CallCount;

            /// <inheritdoc />
            Task IInitializeAsync.InitializeTask { get; set; }

            /// <inheritdoc />
            Task IInitializeAsync.InitializeAsync()
            {
                CallCount++;
                return Hold.Task;
            }
        }

        /// <summary> 受け取ったトークンを記録する初期化。 </summary>
        private sealed class TokenInitializer : IInitializeAsync
        {
            internal CancellationToken Received;

            /// <inheritdoc />
            Task IInitializeAsync.InitializeTask { get; set; }

            /// <inheritdoc />
            Task IInitializeAsync.InitializeAsync() => throw new InvalidOperationException();

            /// <inheritdoc />
            Task IInitializeAsync.InitializeAsync(CancellationToken token)
            {
                Received = token;
                return Task.CompletedTask;
            }
        }
    }
}
