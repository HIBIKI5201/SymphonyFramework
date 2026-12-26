using System;
using System.Threading;
using System.Threading.Tasks;

using UnityEngine;

namespace SymphonyFramework.PartituraModule
{
    // 登録を待って取得する部分。
    public static partial class Partitura
    {
        #region 外部向けAPI

        /// <summary>
        ///     指定した型のインスタンスを非同期で取得する。
        /// </summary>
        /// <typeparam name="T">取得したいインスタンスの型。</typeparam>
        /// <param name="grace"> 最大待機時間（秒）。 </param>
        /// <param name="token">キャンセルトークン。</param>
        /// <returns> 指定した型のインスタンス。 </returns>
        /// <exception cref="TimeoutException"> 制限時間内にインスタンスが登録されなかった場合。 </exception>
        /// <exception cref="OperationCanceledException"> 呼び出し側から処理が中断された場合。 </exception>
        public static Awaitable<T> GetAsync<T>(
            byte grace = 120,
            CancellationToken token = default) where T : class
        {
            // 登録待機を開始できるCompositionが構築済みであることを保証する。
            EnsureInitialized();
            return SymphonyFramework.Utility.Awaitable.FromTask(GetInstanceInternalAsync<T>(grace, token));
        }

        /// <summary>
        ///     指定した型のインスタンスを非同期で取得する。
        /// </summary>
        /// <typeparam name="T"> 取得したいインスタンスの型。 </typeparam>
        /// <param name="grace"> 最大待機時間（秒）。 </param>
        /// <param name="token"> キャンセルトークン。 </param>
        /// <returns> 制限時間内に取得できた場合はtrueとインスタンス。 </returns>
        /// <remarks> 呼び出し側からのキャンセルは失敗へ変換せず伝播する。 </remarks>
        /// <exception cref="OperationCanceledException"> 呼び出し側から処理が中断された場合。 </exception>
        public static Awaitable<(bool success, T result)> TryGetAsync<T>(
            byte grace = 120,
            CancellationToken token = default)
            where T : class
        {
            // 登録待機を開始できるCompositionが構築済みであることを保証する。
            EnsureInitialized();
            return SymphonyFramework.Utility.Awaitable.FromTask(
                TryGetInstanceInternalAsync<T>(grace, token));
        }

        /// <summary>
        ///     指定型の登録後にpayload付きアクションを実行する。
        /// </summary>
        /// <remarks> 既に登録済みの場合は即座に実行する。破棄済みのUnity Objectは未登録として扱う。 </remarks>
        /// <typeparam name="T">待機するインスタンスの型。</typeparam>
        /// <param name="action">実行するアクション。引数として登録されたインスタンスを受け取る。</param>
        public static void WhenRegistered<T>(Action<T> action) where T : class
        {
            // 登録状態と待機一覧を利用できるCompositionが構築済みであることを保証する。
            EnsureInitialized();

            // 登録時まで失敗を遅らせないよう、nullのcallbackは待機一覧へ追加しない。
            if (action == null) { throw new ArgumentNullException(nameof(action)); }

            // 利用可能なインスタンスが登録済みなら、即座にアクションを実行する。
            // 破棄済みのUnity Objectは渡さず、次の登録を待つ。
            if (TryGet(out T instance))
            {
                action(instance);
                return;
            }

            _service.RegisterWaitingAction(action);
        }

        #endregion

        #region 内部処理

        /// <summary>
        ///     登録されるまで待機してインスタンスを取得する。
        /// </summary>
        /// <typeparam name="T"> 取得したいインスタンスの型。 </typeparam>
        /// <param name="grace"> 最大待機時間（秒）。 </param>
        /// <param name="token"> キャンセルトークン。 </param>
        /// <returns> 指定した型のインスタンス。 </returns>
        /// <remarks>
        ///     待機とキャンセルはTaskで管理し、公開面だけAwaitableへ変換する。
        /// </remarks>
        private static async Task<T> GetInstanceInternalAsync<T>(
            byte grace,
            CancellationToken token) where T : class
        {
            // 既に登録されている場合は、待機callbackを作らず即座に返す。
            if (TryGet<T>(out T instance)) { return instance; }

            // ResetRuntimeStateでstatic参照が変わっても、同じServiceから待機解除できるよう固定する。
            PartituraService service = _service;
            TaskCompletionSource<T> completionSource = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Action<T> locatedHandler = value => completionSource.TrySetResult(value);

            // 登録通知を受け取る経路を、タイムアウトとキャンセルの設定前に確保する。
            service.RegisterWaitingAction(locatedHandler);

            // タイムアウトと呼び出し側キャンセルを、同じ完了ソースへ競合可能な形で接続する。
            using CancellationTokenSource timeoutSource = new();
            using CancellationTokenRegistration timeoutRegistration = timeoutSource.Token.Register(() =>
            {
                completionSource.TrySetException(
                    new TimeoutException(
                        $"[{nameof(Partitura)}] {typeof(T).FullName} の登録待機が{grace}秒でタイムアウトしました。"));
            });
            using CancellationTokenRegistration cancellationRegistration = token.Register(
                () => completionSource.TrySetCanceled());


            timeoutSource.CancelAfter(grace * 1000);

            // 完了理由にかかわらず、残った待機callbackを必ず解除する。
            try
            {
                return await completionSource.Task;
            }
            finally
            {
                service.UnregisterWaitingAction(locatedHandler);
            }
        }

        /// <summary>
        ///     制限時間内にインスタンスを取得する。
        /// </summary>
        /// <typeparam name="T"> 取得したいインスタンスの型。 </typeparam>
        /// <param name="grace"> 最大待機時間（秒）。 </param>
        /// <param name="token"> キャンセルトークン。 </param>
        /// <returns> 取得の成否と結果。 </returns>
        /// <remarks> 期限超過だけを失敗へ変換し、呼び出し側のキャンセルは伝播する。 </remarks>
        private static async Task<(bool success, T result)> TryGetInstanceInternalAsync<T>(
            byte grace,
            CancellationToken token)
            where T : class
        {
            // 登録待機が完了した場合は、取得結果と参照の有無を返す。
            try
            {
                T result = await GetInstanceInternalAsync<T>(grace, token);
                return (result != null, result);
            }
            catch (TimeoutException)
            {
                // 公開Try APIでは期限超過だけを例外ではなく取得失敗へ変換する。
                return (false, null);
            }
        }

        #endregion
    }
}
