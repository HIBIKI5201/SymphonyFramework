using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;

using SymphonyFramework.Debugger;

using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Utility
{
    /// <summary>
    ///     UnityのAwaitableを合成し、Taskとの相互変換を提供する。
    /// </summary>
    /// <remarks>
    ///     未完了側を安全に消費する一般契約が無いため、WhenAnyは提供しない。
    /// </remarks>
    // 6.x の名前（SymphonyFrameWork.Utility）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Utility",
        sourceAssembly: "SymphonyFrameWork",
        sourceClassName: "SymphonyAwaitable")]
    public static partial class Awaitable
    {
        #region 外部向けAPI

        /// <summary>
        ///     同期的に完了するAwaitableを作成する。
        /// </summary>
        /// <remarks> Awaitableは再awaitできないため、呼び出しごとに新しいインスタンスを返す。 </remarks>
        /// <returns> 新しく作成した完了済みAwaitable。 </returns>
        public static UnityEngine.Awaitable Completed()
        {
            // プール済みAwaitableの共有を避け、呼び出しごとに一度だけawaitできる完了ソースを所有する。
            AwaitableCompletionSource completionSource = new();
            completionSource.SetResult();
            return completionSource.Awaitable;
        }

        /// <summary>
        ///     指定した結果で同期的に完了するAwaitableを作成する。
        /// </summary>
        /// <remarks> Awaitableは再awaitできないため、呼び出しごとに新しいインスタンスを返す。 </remarks>
        /// <typeparam name="T"> 結果の型。 </typeparam>
        /// <param name="result"> 完了結果。 </param>
        /// <returns> 新しく作成した完了済みAwaitable。 </returns>
        public static UnityEngine.Awaitable<T> FromResult<T>(T result)
        {
            // 結果型ごとに専用ソースを作り、一度だけawaitできる結果付きAwaitableを返す。
            AwaitableCompletionSource<T> completionSource = new();
            completionSource.SetResult(result);
            return completionSource.Awaitable;
        }

        /// <summary>
        ///     指定したすべてのAwaitableを一度ずつ待機する。
        /// </summary>
        /// <remarks>
        ///     渡したAwaitableはこのメソッドだけでawaitする。空配列は同期的に完了する。
        ///     途中で失敗しても全要素を消費し、最初の例外またはキャンセルを最後に通知する。
        /// </remarks>
        /// <param name="awaitables"> 待機するAwaitableの一覧。 </param>
        /// <returns> すべてのAwaitableを消費したときに完了するAwaitable。 </returns>
        /// <exception cref="ArgumentNullException">
        ///     <paramref name="awaitables"/>またはその要素がnullの場合に送出する。
        /// </exception>
        public static async UnityEngine.Awaitable WhenAll(params UnityEngine.Awaitable[] awaitables)
        {
            // 一部を消費した後でnullに失敗すると残りを安全に再利用できないため、開始前に全要素を検証する。
            ValidateAwaitables(awaitables, nameof(awaitables));

            Exception firstException = null;
            OperationCanceledException firstCancellation = null;

            // Awaitableは一度だけawaitできるため、このメソッドを唯一のconsumerとして全要素を最後まで消費する。
            for (int i = 0; i < awaitables.Length; i++)
            {
                try
                {
                    await awaitables[i];
                }
                catch (OperationCanceledException exception)
                {
                    firstCancellation ??= exception;
                }
                catch (Exception exception)
                {
                    firstException ??= exception;
                }
            }

            // 全要素の消費後は、通常の失敗をキャンセルより優先して最初の例外を元スタック付きで通知する。
            if (firstException != null) { ExceptionDispatchInfo.Capture(firstException).Throw(); }

            // 通常例外が無くキャンセルだけが発生した場合は、最初のキャンセルを元スタック付きで通知する。
            if (firstCancellation != null) { ExceptionDispatchInfo.Capture(firstCancellation).Throw(); }
        }

        /// <summary>
        ///     指定したすべてのAwaitableを一度ずつ待機する。
        /// </summary>
        /// <remarks>
        ///     渡したAwaitableはこのメソッドだけでawaitする。空配列は同期的に完了する。
        ///     途中で失敗しても全要素を消費し、最初の例外またはキャンセルを最後に通知する。
        /// </remarks>
        /// <typeparam name="T"> 結果の型。 </typeparam>
        /// <param name="awaitables"> 待機するAwaitableの一覧。 </param>
        /// <returns> 入力と同じ順序で格納した結果配列。 </returns>
        /// <exception cref="ArgumentNullException">
        ///     <paramref name="awaitables"/>またはその要素がnullの場合に送出する。
        /// </exception>
        public static async UnityEngine.Awaitable<T[]> WhenAll<T>(params UnityEngine.Awaitable<T>[] awaitables)
        {
            // 一部を消費した後でnullに失敗すると残りを安全に再利用できないため、開始前に全要素を検証する。
            ValidateAwaitables(awaitables, nameof(awaitables));

            T[] results = new T[awaitables.Length];
            Exception firstException = null;
            OperationCanceledException firstCancellation = null;

            // Awaitableは一度だけawaitできるため、このメソッドだけで全要素を消費し入力順の位置へ格納する。
            for (int i = 0; i < awaitables.Length; i++)
            {
                try
                {
                    results[i] = await awaitables[i];
                }
                catch (OperationCanceledException exception)
                {
                    firstCancellation ??= exception;
                }
                catch (Exception exception)
                {
                    firstException ??= exception;
                }
            }

            // 全要素の消費後は、通常の失敗をキャンセルより優先して最初の例外を元スタック付きで通知する。
            if (firstException != null) { ExceptionDispatchInfo.Capture(firstException).Throw(); }

            // 通常例外が無くキャンセルだけが発生した場合は、最初のキャンセルを元スタック付きで通知する。
            if (firstCancellation != null) { ExceptionDispatchInfo.Capture(firstCancellation).Throw(); }

            return results;
        }

        /// <summary>
        ///     指定したAwaitableの完了後に処理を実行する。
        /// </summary>
        /// <param name="awaitable"> 完了を待機するAwaitable。 </param>
        /// <param name="action"> 完了後に実行する処理。nullの場合は何も実行しない。 </param>
        /// <param name="token"> 後続処理を中止するためのトークン。 </param>
        /// <returns> 指定した処理の実行完了を表すAwaitable。 </returns>
        public static async UnityEngine.Awaitable OnComplete(
            this UnityEngine.Awaitable awaitable,
            Action action,
            CancellationToken token = default)
        {
            // 元Awaitableを先に唯一のconsumerとして消費し、その正常完了後だけ後続処理を検討する。
            await awaitable;

            // 元処理の完了後に呼び出し側が不要になった場合は、後続の副作用だけを抑止する。
            if (token.IsCancellationRequested) { return; }

            action?.Invoke();
        }

        /// <summary>
        ///     条件がtrueになるまで待機する。
        /// </summary>
        /// <remarks> 条件が最初からtrueの場合は同期的に完了する。 </remarks>
        /// <param name="predicate"> 待機を完了するときにtrueを返す条件。 </param>
        /// <param name="token"> 待機だけを中断するためのトークン。 </param>
        /// <returns> 条件がtrueになったときに完了するAwaitable。 </returns>
        /// <exception cref="ArgumentNullException">
        ///     <paramref name="predicate"/>がnullの場合に送出する。
        /// </exception>
        /// <exception cref="OperationCanceledException"> 待機がキャンセルされた場合に送出する。 </exception>
        public static UnityEngine.Awaitable WaitUntil(
            Func<bool> predicate,
            CancellationToken token = default)
        {
            // 条件を評価するループへnullを渡さず、呼び出し時点で誤りを通知する。
            if (predicate == null) { throw new ArgumentNullException(nameof(predicate)); }

            // 条件待機を一箇所へ集約し、trueになるまでの待機を否定条件で表す。
            return WaitWhile(() => !predicate.Invoke(), token);
        }

        /// <summary>
        ///     条件がtrueの間待機する。
        /// </summary>
        /// <remarks> 条件が最初からfalseの場合は同期的に完了する。 </remarks>
        /// <param name="predicate"> 待機を継続する間trueを返す条件。 </param>
        /// <param name="token"> 待機だけを中断するためのトークン。 </param>
        /// <returns> 条件がfalseになったときに完了するAwaitable。 </returns>
        /// <exception cref="ArgumentNullException">
        ///     <paramref name="predicate"/>がnullの場合に送出する。
        /// </exception>
        /// <exception cref="OperationCanceledException"> 待機がキャンセルされた場合に送出する。 </exception>
        public static async UnityEngine.Awaitable WaitWhile(
            Func<bool> predicate,
            CancellationToken token = default)
        {
            // 条件を評価するループへnullを渡さず、呼び出し時点で誤りを通知する。
            if (predicate == null) { throw new ArgumentNullException(nameof(predicate)); }

            // 条件が最初からfalseでも、開始前のキャンセルだけは見落とさず通知する。
            token.ThrowIfCancellationRequested();

            // 条件がtrueの間だけ次フレームへ進み、各再開後にもキャンセルを確認する。
            while (predicate.Invoke())
            {
                await UnityEngine.Awaitable.NextFrameAsync(token);
                token.ThrowIfCancellationRequested();
            }
        }

        #endregion

        #region 内部処理

        /// <summary>
        ///     Awaitable配列と各要素がnullでないことを検証する。
        /// </summary>
        /// <param name="awaitables"> 検証する配列。 </param>
        /// <param name="parameterName"> 公開API上の引数名。 </param>
        private static void ValidateAwaitables(
            UnityEngine.Awaitable[] awaitables,
            string parameterName)
        {
            // 配列自体が無い場合は要素検証を開始できないため、公開引数名で通知する。
            if (awaitables == null) { throw new ArgumentNullException(parameterName); }

            // Awaitableを一つも消費しない段階で、全要素の有効性を確認する。
            for (int i = 0; i < awaitables.Length; i++)
            {
                // null要素は一度だけawaitする契約を満たせないため、添字を含む引数名で通知する。
                if (awaitables[i] == null)
                {
                    throw new ArgumentNullException(
                        $"{parameterName}[{i}]",
                        "Awaitableの要素にnullは指定できません。");
                }
            }
        }

        /// <summary>
        ///     結果付きAwaitable配列と各要素がnullでないことを検証する。
        /// </summary>
        /// <typeparam name="T"> Awaitableの結果型。 </typeparam>
        /// <param name="awaitables"> 検証する配列。 </param>
        /// <param name="parameterName"> 公開API上の引数名。 </param>
        private static void ValidateAwaitables<T>(
            UnityEngine.Awaitable<T>[] awaitables,
            string parameterName)
        {
            // 配列自体が無い場合は要素検証を開始できないため、公開引数名で通知する。
            if (awaitables == null) { throw new ArgumentNullException(parameterName); }

            // Awaitableを一つも消費しない段階で、全要素の有効性を確認する。
            for (int i = 0; i < awaitables.Length; i++)
            {
                // null要素は一度だけawaitする契約を満たせないため、添字を含む引数名で通知する。
                if (awaitables[i] == null)
                {
                    throw new ArgumentNullException(
                        $"{parameterName}[{i}]",
                        "Awaitableの要素にnullは指定できません。");
                }
            }
        }

        #endregion
    }
}
