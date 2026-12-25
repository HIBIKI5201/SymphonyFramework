using System;
using System.Threading;
using System.Threading.Tasks;

using UnityEngine;

namespace SymphonyFramework.Utility
{
    /// <remarks> Taskとの相互変換を提供する。 </remarks>
    public static partial class Awaitable
    {
        #region 外部向けAPI

        /// <summary>
        ///     結果付きTaskを一度だけ待機できるAwaitableへ変換する。
        /// </summary>
        /// <remarks>
        ///     tokenは待機だけをキャンセルする。元Taskは完了まで観測し、待機側をメインスレッドで再開する。
        /// </remarks>
        /// <typeparam name="T"> 結果の型。 </typeparam>
        /// <param name="task"> 変換する外部Task。 </param>
        /// <param name="token"> ブリッジの待機だけを中断するためのトークン。 </param>
        /// <returns> 元Taskの結果を通知するAwaitable。 </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="task"/>がnullの場合に送出する。 </exception>
        public static UnityEngine.Awaitable<T> FromTask<T>(
            Task<T> task,
            CancellationToken token = default)
        {
            // 変換元が無い場合はobserverを構築せず、呼び出し時点で誤りを通知する。
            if (task == null) { throw new ArgumentNullException(nameof(task)); }

            // Taskの完了と待機キャンセルの競合を一度だけ解決する専用状態を、変換ごとに所有する。
            TaskBridgeState<T> bridgeState = new();
            CancellationRegistrationOwner registrationOwner = new();
            RegisterCancellation(
                token,
                () => RunOnMainThread(bridgeState.CancelWait),
                registrationOwner);
            // 待機が先にキャンセルされても元Taskの例外を未観測にしないよう、observerは最後まで残す。
            ObserveTask(task, bridgeState);
            return AwaitBridgeAsync(bridgeState.Awaitable, registrationOwner);
        }

        /// <summary>
        ///     Taskを一度だけ待機できるAwaitableへ変換する。
        /// </summary>
        /// <remarks>
        ///     tokenは待機だけをキャンセルする。元Taskは完了まで観測し、待機側をメインスレッドで再開する。
        /// </remarks>
        /// <param name="task"> 変換する外部Task。 </param>
        /// <param name="token"> ブリッジの待機だけを中断するためのトークン。 </param>
        /// <returns> 元Taskの完了を通知するAwaitable。 </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="task"/>がnullの場合に送出する。 </exception>
        public static UnityEngine.Awaitable FromTask(
            Task task,
            CancellationToken token = default)
        {
            // 変換元が無い場合はobserverを構築せず、呼び出し時点で誤りを通知する。
            if (task == null) { throw new ArgumentNullException(nameof(task)); }

            // Taskの完了と待機キャンセルの競合を一度だけ解決する専用状態を、変換ごとに所有する。
            TaskBridgeState bridgeState = new();
            CancellationRegistrationOwner registrationOwner = new();
            RegisterCancellation(
                token,
                () => RunOnMainThread(bridgeState.CancelWait),
                registrationOwner);
            // 待機が先にキャンセルされても元Taskの例外を未観測にしないよう、observerは最後まで残す。
            ObserveTask(task, bridgeState);
            return AwaitBridgeAsync(bridgeState.Awaitable, registrationOwner);
        }

        /// <summary>
        ///     一度だけ待機できるAwaitableをTaskへ変換する。
        /// </summary>
        /// <remarks>
        ///     tokenは返すTaskだけをキャンセルする。元Awaitableは唯一のconsumerが最後まで消費する。
        /// </remarks>
        /// <param name="awaitable"> 変換するAwaitable。呼び出し側で別途awaitしてはならない。 </param>
        /// <param name="token"> 返すTaskの待機だけを中断するためのトークン。 </param>
        /// <returns> 元Awaitableの完了を通知するTask。 </returns>
        /// <exception cref="ArgumentNullException">
        ///     <paramref name="awaitable"/>がnullの場合に送出する。
        /// </exception>
        public static Task AsTask(
            UnityEngine.Awaitable awaitable,
            CancellationToken token = default)
        {
            // 変換元が無い場合は完了ソースを構築せず、呼び出し時点で誤りを通知する。
            if (awaitable == null) { throw new ArgumentNullException(nameof(awaitable)); }

            // Awaitableを唯一のconsumerとして消費し、外部向けTaskの継続は非同期に実行して再入を避ける。
            TaskCompletionSource<bool> completionSource = new(
                TaskCreationOptions.RunContinuationsAsynchronously);
            CancellationRegistrationOwner registrationOwner = new();
            RegisterCancellation(
                token,
                () => completionSource.TrySetCanceled(),
                registrationOwner);
            // 返却Taskが先にキャンセルされても、プール返却と例外観測のため元Awaitableを最後まで消費する。
            _ = ObserveAwaitableAsync(awaitable, completionSource);
            _ = DisposeRegistrationAfterCompletionAsync(
                completionSource.Task,
                registrationOwner);
            return completionSource.Task;
        }

        /// <summary>
        ///     一度だけ待機できる結果付きAwaitableをTaskへ変換する。
        /// </summary>
        /// <remarks>
        ///     tokenは返すTaskだけをキャンセルする。元Awaitableは唯一のconsumerが最後まで消費する。
        /// </remarks>
        /// <typeparam name="T"> 結果の型。 </typeparam>
        /// <param name="awaitable"> 変換するAwaitable。呼び出し側で別途awaitしてはならない。 </param>
        /// <param name="token"> 返すTaskの待機だけを中断するためのトークン。 </param>
        /// <returns> 元Awaitableの結果を通知するTask。 </returns>
        /// <exception cref="ArgumentNullException">
        ///     <paramref name="awaitable"/>がnullの場合に送出する。
        /// </exception>
        public static Task<T> AsTask<T>(
            UnityEngine.Awaitable<T> awaitable,
            CancellationToken token = default)
        {
            // 変換元が無い場合は完了ソースを構築せず、呼び出し時点で誤りを通知する。
            if (awaitable == null) { throw new ArgumentNullException(nameof(awaitable)); }

            // Awaitableを唯一のconsumerとして消費し、外部向けTaskの継続は非同期に実行して再入を避ける。
            TaskCompletionSource<T> completionSource = new(
                TaskCreationOptions.RunContinuationsAsynchronously);
            CancellationRegistrationOwner registrationOwner = new();
            RegisterCancellation(
                token,
                () => completionSource.TrySetCanceled(),
                registrationOwner);
            // 返却Taskが先にキャンセルされても、プール返却と例外観測のため元Awaitableを最後まで消費する。
            _ = ObserveAwaitableAsync(awaitable, completionSource);
            _ = DisposeRegistrationAfterCompletionAsync(
                completionSource.Task,
                registrationOwner);
            return completionSource.Task;
        }

        #endregion

        #region 内部処理

        /// <summary>
        ///     tokenのキャンセルを登録し、登録の所有権をownerへ移す。
        /// </summary>
        /// <param name="token"> 登録元のトークン。 </param>
        /// <param name="cancelAction"> キャンセル時に実行する処理。 </param>
        /// <param name="registrationOwner"> 登録を解放する所有者。 </param>
        private static void RegisterCancellation(
            CancellationToken token,
            Action cancelAction,
            CancellationRegistrationOwner registrationOwner)
        {
            // キャンセル不能なtokenでは登録と解放管理が不要なため、何も所有しない。
            if (!token.CanBeCanceled) { return; }

            // Register直後にキャンセル処理が完了しても、owner側が登録を即時解放できるよう所有権を渡す。
            CancellationTokenRegistration registration = token.Register(cancelAction);
            registrationOwner.SetRegistration(registration);
        }

        /// <summary>
        ///     結果なしTaskを最後まで観測し、待機中ならブリッジを完了する。
        /// </summary>
        /// <param name="task"> 観測するTask。 </param>
        /// <param name="bridgeState"> 完了結果を通知するブリッジ状態。 </param>
        private static void ObserveTask(Task task, TaskBridgeState bridgeState)
        {
            // 待機キャンセル後も元Taskの例外を観測し、完了通知だけをメインスレッドへ戻す。
            _ = task.ContinueWith(
                completedTask =>
                {
                    Exception exception = completedTask.IsFaulted
                        ? GetObservedException(completedTask)
                        : null;
                    bool isCanceled = completedTask.IsCanceled;
                    RunOnMainThread(
                        () => bridgeState.Complete(exception, isCanceled));
                },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        /// <summary>
        ///     結果付きTaskを最後まで観測し、待機中ならブリッジを完了する。
        /// </summary>
        /// <typeparam name="T"> Taskの結果型。 </typeparam>
        /// <param name="task"> 観測するTask。 </param>
        /// <param name="bridgeState"> 完了結果を通知するブリッジ状態。 </param>
        private static void ObserveTask<T>(
            Task<T> task,
            TaskBridgeState<T> bridgeState)
        {
            // 待機キャンセル後も元Taskの例外を観測し、完了通知だけをメインスレッドへ戻す。
            _ = task.ContinueWith(
                completedTask =>
                {
                    Exception exception = completedTask.IsFaulted
                        ? GetObservedException(completedTask)
                        : null;
                    bool isCanceled = completedTask.IsCanceled;
                    T result = default;

                    // 正常完了時だけ結果を取り出し、faultedまたはcanceled状態でGetResultを重ねて呼ばない。
                    if (exception == null && !isCanceled) { result = completedTask.GetAwaiter().GetResult(); }

                    RunOnMainThread(
                        () => bridgeState.Complete(exception, isCanceled, result));
                },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        /// <summary>
        ///     指定処理をメインスレッドで実行し、既にメインスレッドなら同期的に実行する。
        /// </summary>
        /// <param name="action"> メインスレッドで実行する処理。 </param>
        private static void RunOnMainThread(Action action)
        {
            // Awaitableを生成したまま放置せず、必ずawaiterを消費してプールへ返却する。
            MainThreadAwaitable awaiter = UnityEngine.Awaitable.MainThreadAsync().GetAwaiter();

            // 既にメインスレッドの場合はフレームを遅らせず、awaiterを同期的に完了させる。
            if (awaiter.IsCompleted)
            {
                awaiter.GetResult();
                action.Invoke();
                return;
            }

            // 別スレッドの場合はメインスレッド復帰後にawaiterを完了させてから処理を実行する。
            awaiter.OnCompleted(
                () =>
                {
                    awaiter.GetResult();
                    action.Invoke();
                });
        }

        /// <summary>
        ///     AwaitableCompletionSourceの完了を待ち、token登録を解放する。
        /// </summary>
        /// <param name="awaitable"> ブリッジが所有するAwaitable。 </param>
        /// <param name="registrationOwner"> 解放する登録の所有者。 </param>
        /// <returns> ブリッジの完了を表すAwaitable。 </returns>
        private static async UnityEngine.Awaitable AwaitBridgeAsync(
            UnityEngine.Awaitable awaitable,
            CancellationRegistrationOwner registrationOwner)
        {
            // 完了ソースのAwaitableはここだけでawaitし、終了後は登録の所有権を必ず解放する。
            try
            {
                await awaitable;
            }
            finally
            {
                registrationOwner.Dispose();
            }
        }

        /// <summary>
        ///     結果付きAwaitableCompletionSourceの完了を待ち、token登録を解放する。
        /// </summary>
        /// <typeparam name="T"> 完了結果の型。 </typeparam>
        /// <param name="awaitable"> ブリッジが所有するAwaitable。 </param>
        /// <param name="registrationOwner"> 解放する登録の所有者。 </param>
        /// <returns> ブリッジの完了結果。 </returns>
        private static async UnityEngine.Awaitable<T> AwaitBridgeAsync<T>(
            UnityEngine.Awaitable<T> awaitable,
            CancellationRegistrationOwner registrationOwner)
        {
            // 結果付きAwaitableはここだけでawaitし、終了後は登録の所有権を必ず解放する。
            try
            {
                return await awaitable;
            }
            finally
            {
                registrationOwner.Dispose();
            }
        }

        /// <summary>
        ///     元Awaitableを最後まで消費し、結果なしTaskへ完了状態を通知する。
        /// </summary>
        /// <param name="awaitable"> 唯一のconsumerとして消費するAwaitable。 </param>
        /// <param name="completionSource"> 完了状態を通知するTaskCompletionSource。 </param>
        /// <returns> observer自体の完了を表すTask。 </returns>
        private static async Task ObserveAwaitableAsync(
            UnityEngine.Awaitable awaitable,
            TaskCompletionSource<bool> completionSource)
        {
            // 元Awaitableの唯一のconsumerとして、プール返却のため全ての終了状態を最後まで観測する。
            try
            {
                await awaitable;
                completionSource.TrySetResult(true);
            }
            catch (OperationCanceledException)
            {
                completionSource.TrySetCanceled();
            }
            catch (Exception exception)
            {
                completionSource.TrySetException(exception);
            }
        }

        /// <summary>
        ///     元Awaitableを最後まで消費し、結果付きTaskへ完了状態を通知する。
        /// </summary>
        /// <typeparam name="T"> 完了結果の型。 </typeparam>
        /// <param name="awaitable"> 唯一のconsumerとして消費するAwaitable。 </param>
        /// <param name="completionSource"> 完了状態を通知するTaskCompletionSource。 </param>
        /// <returns> observer自体の完了を表すTask。 </returns>
        private static async Task ObserveAwaitableAsync<T>(
            UnityEngine.Awaitable<T> awaitable,
            TaskCompletionSource<T> completionSource)
        {
            // 元Awaitableの唯一のconsumerとして、プール返却のため全ての終了状態を最後まで観測する。
            try
            {
                T result = await awaitable;
                completionSource.TrySetResult(result);
            }
            catch (OperationCanceledException)
            {
                completionSource.TrySetCanceled();
            }
            catch (Exception exception)
            {
                completionSource.TrySetException(exception);
            }
        }

        /// <summary>
        ///     Taskの完了状態を観測してからtoken登録を解放する。
        /// </summary>
        /// <param name="task"> 完了を観測するTask。 </param>
        /// <param name="registrationOwner"> 解放する登録の所有者。 </param>
        /// <returns> 登録解放処理の完了を表すTask。 </returns>
        private static async Task DisposeRegistrationAfterCompletionAsync(
            Task task,
            CancellationRegistrationOwner registrationOwner)
        {
            // Taskの結果は公開側へ任せ、このobserverは終了状態を消費して登録解放だけを保証する。
            try
            {
                await task.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // 返却Taskのキャンセルは公開契約であり、登録解放側では観測だけを行う。
            }
            catch (Exception)
            {
                // 返却Taskの例外は公開契約であり、登録解放側では観測だけを行う。
            }
            finally
            {
                registrationOwner.Dispose();
            }
        }

        /// <summary>
        ///     Taskの例外を観測し、ブリッジへ通知する例外を選ぶ。
        /// </summary>
        /// <param name="task"> faulted状態のTask。 </param>
        /// <returns> 単一例外の場合は元例外、複数例外の場合はAggregateException。 </returns>
        private static Exception GetObservedException(Task task)
        {
            AggregateException aggregateException = task.Exception;

            // 単一例外ではAggregateExceptionの包装を外し、元Taskの失敗を直接通知する。
            if (aggregateException.InnerExceptions.Count == 1) { return aggregateException.InnerException; }

            return aggregateException;
        }

        /// <summary>
        ///     CancellationTokenRegistrationを1つだけ所有して解放する。
        /// </summary>
        private sealed class CancellationRegistrationOwner : IDisposable
        {
            #region 外部向けAPI

            /// <summary>
            ///     登録の所有権を設定し、既に解放済みなら即座に解放する。
            /// </summary>
            /// <param name="registration"> 所有する登録。 </param>
            public void SetRegistration(CancellationTokenRegistration registration)
            {
                bool disposeImmediately;

                // 登録設定と解放が別スレッドで競合しても、所有権を一方だけに確定する。
                lock (_gate)
                {
                    disposeImmediately = _isDisposed;

                    // ownerが有効な間だけ登録を保持し、後続のDisposeへ解放責任を移す。
                    if (!disposeImmediately)
                    {
                        _registration = registration;
                        _hasRegistration = true;
                    }
                }

                // Disposeが先に完了していた場合は、ownerへ保持せず呼び出し側で直ちに解放する。
                if (disposeImmediately) { registration.Dispose(); }
            }

            /// <summary>
            ///     所有する登録を一度だけ解放する。
            /// </summary>
            public void Dispose()
            {
                CancellationTokenRegistration registration = default;
                bool hasRegistration;

                // 多重Disposeと登録設定との競合をlock内で解決し、解放対象だけを外へ取り出す。
                lock (_gate)
                {
                    // 既に解放済みの場合は、同じ登録を二重にDisposeしない。
                    if (_isDisposed) { return; }

                    _isDisposed = true;
                    hasRegistration = _hasRegistration;

                    // 登録を所有している場合だけフィールドから切り離し、再解放できない状態にする。
                    if (hasRegistration)
                    {
                        registration = _registration;
                        _registration = default;
                        _hasRegistration = false;
                    }
                }

                // CancellationTokenRegistration.Disposeによるコールバック待機をlock外で行う。
                if (hasRegistration) { registration.Dispose(); }
            }

            #endregion

            #region 内部処理

            private readonly object _gate = new();
            private CancellationTokenRegistration _registration;
            private bool _hasRegistration;
            private bool _isDisposed;

            #endregion
        }

        /// <summary>
        ///     結果なしTaskとAwaitableCompletionSourceの競合を一度だけ解決する。
        /// </summary>
        private sealed class TaskBridgeState
        {
            #region 外部向けAPI

            /// <summary> ブリッジが所有する、一度だけ待機可能なAwaitable。 </summary>
            public UnityEngine.Awaitable Awaitable => _completionSource.Awaitable;

            /// <summary>
            ///     ブリッジの待機だけをキャンセルする。
            /// </summary>
            public void CancelWait()
            {
                // Task完了との競合に勝った側だけが、プール対象の完了ソースを一度だけ完了させる。
                if (Interlocked.CompareExchange(ref _isCompleted, 1, 0) == 0) { _completionSource.SetCanceled(); }
            }

            /// <summary>
            ///     待機中の場合だけ元Taskの完了状態を通知する。
            /// </summary>
            /// <param name="exception"> 元Taskから観測した例外。 </param>
            /// <param name="isCanceled"> 元Taskがキャンセルされた場合はtrue。 </param>
            public void Complete(Exception exception, bool isCanceled)
            {
                // キャンセルまたは別の完了通知が先行した場合は、完了ソースへ二重通知しない。
                if (Interlocked.CompareExchange(ref _isCompleted, 1, 0) != 0) { return; }

                // faultをキャンセルより優先し、どちらでもなければ正常完了として通知する。
                if (exception != null) { _completionSource.SetException(exception); }
                else if (isCanceled) { _completionSource.SetCanceled(); }
                else { _completionSource.SetResult(); }
            }

            #endregion

            #region 内部処理

            private readonly AwaitableCompletionSource _completionSource = new();
            private int _isCompleted;

            #endregion
        }

        /// <summary>
        ///     結果付きTaskとAwaitableCompletionSourceの競合を一度だけ解決する。
        /// </summary>
        /// <typeparam name="T"> Taskの結果型。 </typeparam>
        private sealed class TaskBridgeState<T>
        {
            #region 外部向けAPI

            /// <summary> ブリッジが所有する、一度だけ待機可能なAwaitable。 </summary>
            public UnityEngine.Awaitable<T> Awaitable => _completionSource.Awaitable;

            /// <summary>
            ///     ブリッジの待機だけをキャンセルする。
            /// </summary>
            public void CancelWait()
            {
                // Task完了との競合に勝った側だけが、プール対象の完了ソースを一度だけ完了させる。
                if (Interlocked.CompareExchange(ref _isCompleted, 1, 0) == 0) { _completionSource.SetCanceled(); }
            }

            /// <summary>
            ///     待機中の場合だけ元Taskの完了状態と結果を通知する。
            /// </summary>
            /// <param name="exception"> 元Taskから観測した例外。 </param>
            /// <param name="isCanceled"> 元Taskがキャンセルされた場合はtrue。 </param>
            /// <param name="result"> 元Taskの完了結果。 </param>
            public void Complete(
                Exception exception,
                bool isCanceled,
                T result)
            {
                // キャンセルまたは別の完了通知が先行した場合は、完了ソースへ二重通知しない。
                if (Interlocked.CompareExchange(ref _isCompleted, 1, 0) != 0) { return; }

                // faultをキャンセルより優先し、どちらでもなければ結果付き正常完了として通知する。
                if (exception != null) { _completionSource.SetException(exception); }
                else if (isCanceled) { _completionSource.SetCanceled(); }
                else { _completionSource.SetResult(result); }
            }

            #endregion

            #region 内部処理

            private readonly AwaitableCompletionSource<T> _completionSource = new();
            private int _isCompleted;

            #endregion
        }

        #endregion
    }
}
