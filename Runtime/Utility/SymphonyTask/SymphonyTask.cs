using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Utility
{
    /// <summary>
    ///     割り当てを抑えたasyncメソッドの戻り値。1回だけawaitできる。
    /// </summary>
    /// <remarks>
    ///     中断せずに終わったメソッドは割り当てを行わず、中断したメソッドの状態は回収後に再利用する。
    ///     中断したメソッドを2回awaitすると<see cref="InvalidOperationException" />になる。
    ///     完了済みの値では例外にならないが、区別できないため頼らず、何度も待つ場合は<see cref="Preserve" />を使う。
    /// </remarks>
    [AsyncMethodBuilder(typeof(SymphonyTaskMethodBuilder))]
    public readonly partial struct SymphonyTask
    {
        #region 外部向けAPI

        /// <summary> 完了済みのタスク。何度でも待てる。 </summary>
        public static SymphonyTask Completed => default;

        /// <summary> 成功、失敗、キャンセルのいずれかで終わっているか。 </summary>
        /// <exception cref="InvalidOperationException"> 既に結果を回収されたタスクの場合。 </exception>
        public bool IsCompleted => _source == null || _source.IsCompleted(_token);

        /// <summary> awaitするためのオブジェクトを返す。 </summary>
        /// <returns> コンパイラーが使う待機用の値。 </returns>
        public SymphonyTaskAwaiter GetAwaiter() => new(this);

        /// <summary>
        ///     何度でも、何箇所からでも待てるタスクへ変える。元のタスクはこの呼び出しが消費する。
        /// </summary>
        /// <returns> 保存や共有ができるタスク。 </returns>
        public SymphonyTask Preserve()
        {
            // 完了状態を持たない値と、もともと共有できる完了状態は、包み直す必要が無い。
            if (_source is null or SymphonyTaskPromise<bool>) { return this; }

            SymphonyTaskPromise<bool> promise = new();
            RelayAsync(this, promise).Forget();
            return new SymphonyTask(promise, 0);
        }

        /// <summary>
        ///     完了を待たずに実行を任せる。失敗はConsoleへ出し、キャンセルは無視する。
        /// </summary>
        public void Forget() => _ = SymphonyTask.ObserveAsync(this);

        /// <summary> <see cref="System.Threading.Tasks.Task" />へ変える。元のタスクはこの呼び出しが消費する。 </summary>
        /// <returns> 同じ結果で完了するTask。 </returns>
        public async Task AsTask() => await this;

        /// <summary> <see cref="UnityEngine.Awaitable" />へ変える。元のタスクはこの呼び出しが消費する。 </summary>
        /// <returns> 同じ結果で完了するAwaitable。 </returns>
        public async UnityEngine.Awaitable AsAwaitable() => await this;

        #endregion

        #region 内部処理

        private readonly ISymphonyTaskSource _source;
        private readonly short _token;

        /// <summary> 完了状態と、その世代からタスクを作る。 </summary>
        /// <param name="source"> 完了状態を持つもの。 </param>
        /// <param name="token"> 発行時の世代。 </param>
        internal SymphonyTask(ISymphonyTaskSource source, short token)
        {
            _source = source;
            _token = token;
        }

        /// <summary> 結果を回収する。 </summary>
        internal void GetResult() => _source?.GetResult(_token);

        /// <summary> 完了後に続ける処理を登録する。 </summary>
        /// <param name="continuation"> 続ける処理。 </param>
        internal void OnCompleted(Action continuation)
        {
            if (_source == null) { continuation.Invoke(); }
            else { _source.OnCompleted(continuation, _token); }
        }

        /// <summary> 1回だけ待てるタスクの結果を、共有できる完了状態へ移す。 </summary>
        /// <param name="task"> 元のタスク。 </param>
        /// <param name="promise"> 移す先。 </param>
        private static async SymphonyTask RelayAsync(SymphonyTask task, SymphonyTaskPromise<bool> promise)
        {
            try
            {
                await task;
            }
            catch (Exception exception)
            {
                promise.TrySetException(exception);
                return;
            }

            // 待っている側の例外を元のタスクの失敗と取り違えないよう、tryの外で完了させる。
            promise.TrySetResult(true);
        }

        /// <summary> 呼び出し元が待たないタスクの失敗を、Consoleへ出す。 </summary>
        /// <param name="task"> 待たれないタスク。 </param>
        /// <returns> 必ず成功で終わるタスク。 </returns>
        internal static async SymphonyTask ObserveAsync(SymphonyTask task)
        {
            try
            {
                await task;
            }
            catch (Exception exception)
            {
                LogUnobserved(exception);
            }
        }

        /// <summary> 待つ側がいない例外をConsoleへ出す。キャンセルは失敗ではないため出さない。 </summary>
        /// <param name="exception"> 待つ側がいない例外。 </param>
        private static void LogUnobserved(Exception exception)
        {
            if (exception is OperationCanceledException) { return; }

            Logger.LogException(exception);
        }

        #endregion
    }

    /// <summary>
    ///     割り当てを抑えたasyncメソッドの、結果を持つ戻り値。1回だけawaitできる。
    /// </summary>
    /// <remarks>
    ///     中断せずに終わったメソッドは割り当てを行わず、中断したメソッドの状態は回収後に再利用する。
    ///     中断したメソッドを2回awaitすると<see cref="InvalidOperationException" />になる。
    ///     完了済みの値では例外にならないが、区別できないため頼らず、何度も待つ場合は<see cref="Preserve" />を使う。
    /// </remarks>
    /// <typeparam name="T"> 結果の型。 </typeparam>
    [AsyncMethodBuilder(typeof(SymphonyTaskMethodBuilder<>))]
    public readonly struct SymphonyTask<T>
    {
        #region 外部向けAPI

        /// <summary> 成功、失敗、キャンセルのいずれかで終わっているか。 </summary>
        /// <exception cref="InvalidOperationException"> 既に結果を回収されたタスクの場合。 </exception>
        public bool IsCompleted => _source == null || _source.IsCompleted(_token);

        /// <summary> awaitするためのオブジェクトを返す。 </summary>
        /// <returns> コンパイラーが使う待機用の値。 </returns>
        public SymphonyTaskAwaiter<T> GetAwaiter() => new(this);

        /// <summary>
        ///     何度でも、何箇所からでも待てるタスクへ変える。元のタスクはこの呼び出しが消費する。
        /// </summary>
        /// <returns> 保存や共有ができるタスク。 </returns>
        public SymphonyTask<T> Preserve()
        {
            // 完了状態を持たない値と、もともと共有できる完了状態は、包み直す必要が無い。
            if (_source is null or SymphonyTaskPromise<T>) { return this; }

            SymphonyTaskPromise<T> promise = new();
            RelayAsync(this, promise).Forget();
            return new SymphonyTask<T>(promise, 0);
        }

        /// <summary>
        ///     完了を待たずに実行を任せる。失敗はConsoleへ出し、キャンセルは無視する。
        /// </summary>
        public void Forget() => _ = SymphonyTask.ObserveAsync(WithoutResult());

        /// <summary> <see cref="System.Threading.Tasks.Task{T}" />へ変える。元のタスクはこの呼び出しが消費する。 </summary>
        /// <returns> 同じ結果で完了するTask。 </returns>
        public async Task<T> AsTask() => await this;

        /// <summary> <see cref="UnityEngine.Awaitable{T}" />へ変える。元のタスクはこの呼び出しが消費する。 </summary>
        /// <returns> 同じ結果で完了するAwaitable。 </returns>
        public async UnityEngine.Awaitable<T> AsAwaitable() => await this;

        /// <summary> 結果を捨て、完了だけを待つタスクへ変える。元のタスクはこの呼び出しが消費する。 </summary>
        /// <returns> 同時に完了するタスク。 </returns>
        public SymphonyTask WithoutResult() => new(_source, _token);

        #endregion

        #region 内部処理

        private readonly ISymphonyTaskSource<T> _source;
        private readonly short _token;
        private readonly T _result;

        /// <summary> 完了状態と、その世代からタスクを作る。 </summary>
        /// <param name="source"> 完了状態を持つもの。 </param>
        /// <param name="token"> 発行時の世代。 </param>
        internal SymphonyTask(ISymphonyTaskSource<T> source, short token)
        {
            _source = source;
            _token = token;
            _result = default;
        }

        /// <summary> 完了済みの結果からタスクを作る。 </summary>
        /// <param name="result"> 処理の結果。 </param>
        internal SymphonyTask(T result)
        {
            _source = null;
            _token = 0;
            _result = result;
        }

        /// <summary> 結果を回収する。 </summary>
        /// <returns> 処理の結果。 </returns>
        internal T GetResult() => _source == null ? _result : _source.GetResult(_token);

        /// <summary> 完了後に続ける処理を登録する。 </summary>
        /// <param name="continuation"> 続ける処理。 </param>
        internal void OnCompleted(Action continuation)
        {
            if (_source == null) { continuation.Invoke(); }
            else { _source.OnCompleted(continuation, _token); }
        }

        /// <summary> 1回だけ待てるタスクの結果を、共有できる完了状態へ移す。 </summary>
        /// <param name="task"> 元のタスク。 </param>
        /// <param name="promise"> 移す先。 </param>
        private static async SymphonyTask RelayAsync(SymphonyTask<T> task, SymphonyTaskPromise<T> promise)
        {
            T result;

            try
            {
                result = await task;
            }
            catch (Exception exception)
            {
                promise.TrySetException(exception);
                return;
            }

            // 待っている側の例外を元のタスクの失敗と取り違えないよう、tryの外で完了させる。
            promise.TrySetResult(result);
        }

        #endregion
    }
}
