using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;

namespace SymphonyFramework.Utility
{
    /// <content> 生成、変換、合成を行うAPI。 </content>
    public readonly partial struct SymphonyTask
    {
        #region 外部向けAPI

        /// <summary> 完了済みの結果からタスクを作る。割り当ては行わず、何度でも待てる。 </summary>
        /// <typeparam name="T"> 結果の型。 </typeparam>
        /// <param name="result"> 処理の結果。 </param>
        /// <returns> 完了済みのタスク。 </returns>
        public static SymphonyTask<T> FromResult<T>(T result) => new(result);

        /// <summary> 失敗したタスクを作る。 </summary>
        /// <param name="exception"> 待った側へ通知する例外。 </param>
        /// <returns> 完了済みのタスク。 </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="exception" />がnullの場合。 </exception>
        public static SymphonyTask FromException(Exception exception) =>
            FromException<bool>(exception).WithoutResult();

        /// <summary> 失敗したタスクを作る。 </summary>
        /// <typeparam name="T"> 結果の型。 </typeparam>
        /// <param name="exception"> 待った側へ通知する例外。 </param>
        /// <returns> 完了済みのタスク。 </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="exception" />がnullの場合。 </exception>
        public static SymphonyTask<T> FromException<T>(Exception exception)
        {
            if (exception == null) { throw new ArgumentNullException(nameof(exception)); }

            SymphonyTaskPromise<T> promise = new();
            promise.TrySetException(exception);
            return new SymphonyTask<T>(promise, 0);
        }

        /// <summary> キャンセルされたタスクを作る。 </summary>
        /// <param name="token"> 原因になったトークン。 </param>
        /// <returns> 完了済みのタスク。 </returns>
        public static SymphonyTask FromCanceled(CancellationToken token = default) =>
            FromException(new OperationCanceledException(token));

        /// <summary> キャンセルされたタスクを作る。 </summary>
        /// <typeparam name="T"> 結果の型。 </typeparam>
        /// <param name="token"> 原因になったトークン。 </param>
        /// <returns> 完了済みのタスク。 </returns>
        public static SymphonyTask<T> FromCanceled<T>(CancellationToken token = default) =>
            FromException<T>(new OperationCanceledException(token));

        /// <summary> <see cref="Task" />の完了を待つタスクを作る。 </summary>
        /// <param name="task"> 変換元。 </param>
        /// <returns> 同じ結果で完了するタスク。 </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="task" />がnullの場合。 </exception>
        public static SymphonyTask From(Task task)
        {
            if (task == null) { throw new ArgumentNullException(nameof(task)); }

            return Convert(task);

            static async SymphonyTask Convert(Task source) => await source;
        }

        /// <summary> <see cref="Task{T}" />の完了を待つタスクを作る。 </summary>
        /// <typeparam name="T"> 結果の型。 </typeparam>
        /// <param name="task"> 変換元。 </param>
        /// <returns> 同じ結果で完了するタスク。 </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="task" />がnullの場合。 </exception>
        public static SymphonyTask<T> From<T>(Task<T> task)
        {
            if (task == null) { throw new ArgumentNullException(nameof(task)); }

            return Convert(task);

            static async SymphonyTask<T> Convert(Task<T> source) => await source;
        }

        /// <summary> <see cref="UnityEngine.Awaitable" />の完了を待つタスクを作る。元のAwaitableはこの呼び出しが消費する。 </summary>
        /// <param name="awaitable"> 変換元。 </param>
        /// <returns> 同じ結果で完了するタスク。 </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="awaitable" />がnullの場合。 </exception>
        public static SymphonyTask From(UnityEngine.Awaitable awaitable)
        {
            if (awaitable == null) { throw new ArgumentNullException(nameof(awaitable)); }

            return Convert(awaitable);

            static async SymphonyTask Convert(UnityEngine.Awaitable source) => await source;
        }

        /// <summary> <see cref="UnityEngine.Awaitable{T}" />の完了を待つタスクを作る。元のAwaitableはこの呼び出しが消費する。 </summary>
        /// <typeparam name="T"> 結果の型。 </typeparam>
        /// <param name="awaitable"> 変換元。 </param>
        /// <returns> 同じ結果で完了するタスク。 </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="awaitable" />がnullの場合。 </exception>
        public static SymphonyTask<T> From<T>(UnityEngine.Awaitable<T> awaitable)
        {
            if (awaitable == null) { throw new ArgumentNullException(nameof(awaitable)); }

            return Convert(awaitable);

            static async SymphonyTask<T> Convert(UnityEngine.Awaitable<T> source) => await source;
        }

        /// <summary>
        ///     すべての完了を待つ。失敗があれば、全件の終了後に先頭の失敗、無ければ先頭のキャンセルを通知する。
        /// </summary>
        /// <param name="tasks"> 待つタスク。 </param>
        /// <returns> 全件が終わると完了するタスク。 </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="tasks" />がnullの場合。 </exception>
        public static SymphonyTask WhenAll(params SymphonyTask[] tasks)
        {
            if (tasks == null) { throw new ArgumentNullException(nameof(tasks)); }

            return WhenAllAsync(tasks);
        }

        /// <summary>
        ///     すべての完了を待ち、結果を渡した順に返す。失敗の通知は結果の無い版と同じ。
        /// </summary>
        /// <typeparam name="T"> 結果の型。 </typeparam>
        /// <param name="tasks"> 待つタスク。 </param>
        /// <returns> 全件が終わると完了するタスク。 </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="tasks" />がnullの場合。 </exception>
        public static SymphonyTask<T[]> WhenAll<T>(params SymphonyTask<T>[] tasks)
        {
            if (tasks == null) { throw new ArgumentNullException(nameof(tasks)); }

            return WhenAllAsync(tasks);
        }

        /// <summary>
        ///     最初に終わった1件を待つ。その1件の失敗とキャンセルは例外で通知する。
        /// </summary>
        /// <remarks>
        ///     残りは止まらない。止める場合は各処理へ渡したトークンをキャンセルする。残りの失敗はConsoleへ出る。
        /// </remarks>
        /// <param name="tasks"> 待つタスク。 </param>
        /// <returns> 最初に終わったタスクの番号。 </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="tasks" />がnullの場合。 </exception>
        /// <exception cref="ArgumentException"> <paramref name="tasks" />が空の場合。 </exception>
        public static SymphonyTask<int> WhenAny(params SymphonyTask[] tasks)
        {
            ValidateCandidates(tasks);
            SymphonyTaskPromise<int> promise = new();

            for (int i = 0; i < tasks.Length; i++)
            {
                _ = RaceAsync(tasks[i], i, promise);
            }

            return new SymphonyTask<int>(promise, 0);
        }

        /// <summary>
        ///     最初に終わった1件の番号と結果を待つ。残りの扱いは結果の無い版と同じ。
        /// </summary>
        /// <typeparam name="T"> 結果の型。 </typeparam>
        /// <param name="tasks"> 待つタスク。 </param>
        /// <returns> 最初に終わったタスクの番号と結果。 </returns>
        /// <exception cref="ArgumentNullException"> <paramref name="tasks" />がnullの場合。 </exception>
        /// <exception cref="ArgumentException"> <paramref name="tasks" />が空の場合。 </exception>
        public static SymphonyTask<(int Index, T Result)> WhenAny<T>(params SymphonyTask<T>[] tasks)
        {
            ValidateCandidates(tasks);
            SymphonyTaskPromise<(int Index, T Result)> promise = new();

            for (int i = 0; i < tasks.Length; i++)
            {
                _ = RaceAsync(tasks[i], i, promise);
            }

            return new SymphonyTask<(int Index, T Result)>(promise, 0);
        }

        #endregion

        #region 内部処理

        /// <summary> 全件を順に回収する。 </summary>
        /// <param name="tasks"> 待つタスク。 </param>
        /// <returns> 全件が終わると完了するタスク。 </returns>
        private static async SymphonyTask WhenAllAsync(SymphonyTask[] tasks)
        {
            Exception failure = null;

            // 途中で失敗しても残りを回収し、状態をプールへ戻して例外の見落としを防ぐ。
            foreach (SymphonyTask task in tasks)
            {
                try
                {
                    await task;
                }
                catch (Exception exception)
                {
                    failure = SelectFailure(failure, exception);
                }
            }

            if (failure != null) { ExceptionDispatchInfo.Capture(failure).Throw(); }
        }

        /// <summary> 全件を順に回収し、結果を渡した順に並べる。 </summary>
        /// <typeparam name="T"> 結果の型。 </typeparam>
        /// <param name="tasks"> 待つタスク。 </param>
        /// <returns> 全件が終わると完了するタスク。 </returns>
        private static async SymphonyTask<T[]> WhenAllAsync<T>(SymphonyTask<T>[] tasks)
        {
            T[] results = new T[tasks.Length];
            Exception failure = null;

            // 途中で失敗しても残りを回収し、状態をプールへ戻して例外の見落としを防ぐ。
            for (int i = 0; i < tasks.Length; i++)
            {
                try
                {
                    results[i] = await tasks[i];
                }
                catch (Exception exception)
                {
                    failure = SelectFailure(failure, exception);
                }
            }

            if (failure != null) { ExceptionDispatchInfo.Capture(failure).Throw(); }

            return results;
        }

        /// <summary> 通知する1件を選ぶ。通常の失敗をキャンセルより優先し、同じ種類なら先のものを残す。 </summary>
        /// <param name="current"> これまでに選んだ例外。無ければnull。 </param>
        /// <param name="next"> 新しく発生した例外。 </param>
        /// <returns> 通知する例外。 </returns>
        private static Exception SelectFailure(Exception current, Exception next)
        {
            bool isUpgrade = current is OperationCanceledException && next is not OperationCanceledException;
            return current == null || isUpgrade ? next : current;
        }

        /// <summary> 競争する1件を待ち、最初なら結果を渡す。 </summary>
        /// <param name="task"> 待つタスク。 </param>
        /// <param name="index"> 渡された順番。 </param>
        /// <param name="promise"> 最初の1件を受け付ける完了状態。 </param>
        private static async SymphonyTask RaceAsync(SymphonyTask task, int index, SymphonyTaskPromise<int> promise)
        {
            try
            {
                await task;
            }
            catch (Exception exception)
            {
                if (!promise.TrySetException(exception)) { LogUnobserved(exception); }

                return;
            }

            promise.TrySetResult(index);
        }

        /// <summary> 競争する1件を待ち、最初なら結果を渡す。 </summary>
        /// <typeparam name="T"> 結果の型。 </typeparam>
        /// <param name="task"> 待つタスク。 </param>
        /// <param name="index"> 渡された順番。 </param>
        /// <param name="promise"> 最初の1件を受け付ける完了状態。 </param>
        private static async SymphonyTask RaceAsync<T>(
            SymphonyTask<T> task,
            int index,
            SymphonyTaskPromise<(int Index, T Result)> promise)
        {
            T result;

            try
            {
                result = await task;
            }
            catch (Exception exception)
            {
                if (!promise.TrySetException(exception)) { LogUnobserved(exception); }

                return;
            }

            promise.TrySetResult((index, result));
        }

        /// <summary> 終わることのない待機を作らないよう、候補があることを確かめる。 </summary>
        /// <typeparam name="TTask"> タスクの型。 </typeparam>
        /// <param name="tasks"> 待つタスク。 </param>
        private static void ValidateCandidates<TTask>(TTask[] tasks)
        {
            if (tasks == null) { throw new ArgumentNullException(nameof(tasks)); }

            if (tasks.Length == 0) { throw new ArgumentException("待つタスクを1件以上渡してください。", nameof(tasks)); }
        }

        #endregion
    }
}
