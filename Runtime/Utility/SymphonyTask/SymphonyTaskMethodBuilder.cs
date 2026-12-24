using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SymphonyFramework.Utility
{
    /// <summary>
    ///     戻り値が<see cref="SymphonyTask" />のasyncメソッドを組み立てる。コンパイラーが使うため、直接呼ばない。
    /// </summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public struct SymphonyTaskMethodBuilder
    {
        #region 外部向けAPI

        /// <summary> 呼び出し元へ返すタスク。 </summary>
        public SymphonyTask Task
        {
            get
            {
                if (_box != null) { return new SymphonyTask(_box, _box.Version); }

                return _exception != null
                    ? SymphonyTask.FromException(_exception)
                    : SymphonyTask.Completed;
            }
        }

        /// <summary> 組み立てを始める。 </summary>
        /// <returns> 空の状態。 </returns>
        public static SymphonyTaskMethodBuilder Create() => default;

        /// <summary> asyncメソッドの最初の区間を実行する。 </summary>
        /// <typeparam name="TStateMachine"> コンパイラーが生成した状態の型。 </typeparam>
        /// <param name="stateMachine"> コンパイラーが生成した状態。 </param>
        public void Start<TStateMachine>(ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine => stateMachine.MoveNext();

        /// <summary> コンパイラーの規約を満たすための空の実装。 </summary>
        /// <param name="stateMachine"> 使用しない。 </param>
        public void SetStateMachine(IAsyncStateMachine stateMachine) { }

        /// <summary> asyncメソッドを成功で終える。 </summary>
        public void SetResult() => _box?.SetResult(true);

        /// <summary> asyncメソッドを例外で終える。 </summary>
        /// <param name="exception"> asyncメソッドから出た例外。 </param>
        public void SetException(Exception exception)
        {
            if (_box == null) { _exception = exception; }
            else { _box.SetException(exception); }
        }

        /// <summary> 待機対象の完了後にasyncメソッドを再開する。 </summary>
        /// <typeparam name="TAwaiter"> 待機対象の型。 </typeparam>
        /// <typeparam name="TStateMachine"> コンパイラーが生成した状態の型。 </typeparam>
        /// <param name="awaiter"> 待機対象。 </param>
        /// <param name="stateMachine"> コンパイラーが生成した状態。 </param>
        public void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine =>
            awaiter.OnCompleted(GetMoveNext(ref stateMachine));

        /// <summary> 待機対象の完了後にasyncメソッドを再開する。 </summary>
        /// <typeparam name="TAwaiter"> 待機対象の型。 </typeparam>
        /// <typeparam name="TStateMachine"> コンパイラーが生成した状態の型。 </typeparam>
        /// <param name="awaiter"> 待機対象。 </param>
        /// <param name="stateMachine"> コンパイラーが生成した状態。 </param>
        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(
            ref TAwaiter awaiter,
            ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine =>
            awaiter.UnsafeOnCompleted(GetMoveNext(ref stateMachine));

        #endregion

        #region 内部処理

        private SymphonyTaskStateMachineBox<bool> _box;
        private Exception _exception;

        /// <summary> 最初の中断で状態をヒープへ移し、再開処理を返す。 </summary>
        /// <typeparam name="TStateMachine"> コンパイラーが生成した状態の型。 </typeparam>
        /// <param name="stateMachine"> コンパイラーが生成した状態。 </param>
        /// <returns> asyncメソッドを再開する処理。 </returns>
        private Action GetMoveNext<TStateMachine>(ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine
        {
            if (_box == null)
            {
                SymphonyTaskStateMachineBox<TStateMachine, bool> box =
                    SymphonyTaskStateMachineBox<TStateMachine, bool>.Rent();

                // このbuilder自身がstateMachineの中にあるため、写す前に設定しないと写した側が完了先を見失う。
                _box = box;
                box.SetStateMachine(ref stateMachine);
            }

            return _box.MoveNextAction;
        }

        #endregion
    }

    /// <summary>
    ///     戻り値が<see cref="SymphonyTask{T}" />のasyncメソッドを組み立てる。コンパイラーが使うため、直接呼ばない。
    /// </summary>
    /// <typeparam name="T"> 結果の型。 </typeparam>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public struct SymphonyTaskMethodBuilder<T>
    {
        #region 外部向けAPI

        /// <summary> 呼び出し元へ返すタスク。 </summary>
        public SymphonyTask<T> Task
        {
            get
            {
                if (_box != null) { return new SymphonyTask<T>(_box, _box.Version); }

                return _exception != null
                    ? SymphonyTask.FromException<T>(_exception)
                    : SymphonyTask.FromResult(_result);
            }
        }

        /// <summary> 組み立てを始める。 </summary>
        /// <returns> 空の状態。 </returns>
        public static SymphonyTaskMethodBuilder<T> Create() => default;

        /// <summary> asyncメソッドの最初の区間を実行する。 </summary>
        /// <typeparam name="TStateMachine"> コンパイラーが生成した状態の型。 </typeparam>
        /// <param name="stateMachine"> コンパイラーが生成した状態。 </param>
        public void Start<TStateMachine>(ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine => stateMachine.MoveNext();

        /// <summary> コンパイラーの規約を満たすための空の実装。 </summary>
        /// <param name="stateMachine"> 使用しない。 </param>
        public void SetStateMachine(IAsyncStateMachine stateMachine) { }

        /// <summary> asyncメソッドを成功で終える。 </summary>
        /// <param name="result"> 戻り値。 </param>
        public void SetResult(T result)
        {
            // 中断せずに終わった場合は、完了状態を作らず値だけを返す。
            if (_box == null) { _result = result; }
            else { _box.SetResult(result); }
        }

        /// <summary> asyncメソッドを例外で終える。 </summary>
        /// <param name="exception"> asyncメソッドから出た例外。 </param>
        public void SetException(Exception exception)
        {
            if (_box == null) { _exception = exception; }
            else { _box.SetException(exception); }
        }

        /// <summary> 待機対象の完了後にasyncメソッドを再開する。 </summary>
        /// <typeparam name="TAwaiter"> 待機対象の型。 </typeparam>
        /// <typeparam name="TStateMachine"> コンパイラーが生成した状態の型。 </typeparam>
        /// <param name="awaiter"> 待機対象。 </param>
        /// <param name="stateMachine"> コンパイラーが生成した状態。 </param>
        public void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine =>
            awaiter.OnCompleted(GetMoveNext(ref stateMachine));

        /// <summary> 待機対象の完了後にasyncメソッドを再開する。 </summary>
        /// <typeparam name="TAwaiter"> 待機対象の型。 </typeparam>
        /// <typeparam name="TStateMachine"> コンパイラーが生成した状態の型。 </typeparam>
        /// <param name="awaiter"> 待機対象。 </param>
        /// <param name="stateMachine"> コンパイラーが生成した状態。 </param>
        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(
            ref TAwaiter awaiter,
            ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine =>
            awaiter.UnsafeOnCompleted(GetMoveNext(ref stateMachine));

        #endregion

        #region 内部処理

        private SymphonyTaskStateMachineBox<T> _box;
        private Exception _exception;
        private T _result;

        /// <summary> 最初の中断で状態をヒープへ移し、再開処理を返す。 </summary>
        /// <typeparam name="TStateMachine"> コンパイラーが生成した状態の型。 </typeparam>
        /// <param name="stateMachine"> コンパイラーが生成した状態。 </param>
        /// <returns> asyncメソッドを再開する処理。 </returns>
        private Action GetMoveNext<TStateMachine>(ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine
        {
            if (_box == null)
            {
                SymphonyTaskStateMachineBox<TStateMachine, T> box =
                    SymphonyTaskStateMachineBox<TStateMachine, T>.Rent();

                // このbuilder自身がstateMachineの中にあるため、写す前に設定しないと写した側が完了先を見失う。
                _box = box;
                box.SetStateMachine(ref stateMachine);
            }

            return _box.MoveNextAction;
        }

        #endregion
    }
}
