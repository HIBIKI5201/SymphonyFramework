using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace SymphonyFramework.Utility
{
    /// <summary>
    ///     中断したasyncメソッドの状態を持ち、結果を回収された時点でプールへ戻る完了状態。
    /// </summary>
    /// <typeparam name="T"> 結果の型。 </typeparam>
    internal abstract class SymphonyTaskStateMachineBox<T> : ISymphonyTaskSource<T>
    {
        #region 内部処理

        /// <summary> 完了済みであることを、続きの処理の欄へ1回の書き込みで表す目印。 </summary>
        private static readonly Action CompletedMarker = () => { };

        private Action _continuation;
        private ExceptionDispatchInfo _exception;
        private T _result;
        private short _version;

        /// <summary> 現在の世代。プールへ戻るたびに変わる。 </summary>
        internal short Version => _version;

        /// <summary> asyncメソッドを再開する処理。 </summary>
        internal abstract Action MoveNextAction { get; }

        /// <summary> 成功で完了させる。 </summary>
        /// <param name="result"> 処理の結果。 </param>
        internal void SetResult(T result)
        {
            _result = result;
            SignalCompleted();
        }

        /// <summary> 例外で完了させる。 </summary>
        /// <param name="exception"> asyncメソッドから出た例外。 </param>
        internal void SetException(Exception exception)
        {
            _exception = ExceptionDispatchInfo.Capture(exception);
            SignalCompleted();
        }

        /// <inheritdoc />
        public bool IsCompleted(short token)
        {
            ValidateToken(token);
            return ReferenceEquals(Volatile.Read(ref _continuation), CompletedMarker);
        }

        /// <inheritdoc />
        public void OnCompleted(Action continuation, short token)
        {
            ValidateToken(token);
            Action previous = Interlocked.CompareExchange(ref _continuation, continuation, null);

            if (previous == null) { return; }

            // 確認と登録の間に完了していた場合は、登録しても呼ばれないためここで続ける。
            if (ReferenceEquals(previous, CompletedMarker))
            {
                continuation.Invoke();
                return;
            }

            throw new InvalidOperationException(
                "同じSymphonyTaskを2箇所から待つことはできません。複数で待つ場合はPreserve()の戻り値を使ってください。");
        }

        /// <inheritdoc />
        public T GetResult(short token)
        {
            if (!IsCompleted(token))
            {
                throw new InvalidOperationException("SymphonyTaskが完了する前に結果を取り出すことはできません。");
            }

            T result = _result;
            ExceptionDispatchInfo exception = _exception;

            // 世代を先に進め、回収後のタスクを使い回した呼び出しを次の利用者の結果と取り違えないようにする。
            unchecked { _version++; }
            _result = default;
            _exception = null;
            Volatile.Write(ref _continuation, null);
            ReturnToPool();

            exception?.Throw();
            return result;
        }

        /// <inheritdoc />
        void ISymphonyTaskSource.GetResult(short token) => GetResult(token);

        /// <summary> 状態を空にしてプールへ戻す。 </summary>
        protected abstract void ReturnToPool();

        /// <summary> 完了を記録し、待っている処理があれば続ける。 </summary>
        private void SignalCompleted()
        {
            // 記録した直後に別スレッドで回収とプールへの返却が起こり得るため、以降はフィールドへ触れない。
            Action continuation = Interlocked.Exchange(ref _continuation, CompletedMarker);
            continuation?.Invoke();
        }

        /// <summary> 回収済みのタスクが使われていないかを確かめる。 </summary>
        /// <param name="token"> タスクを発行したときの世代。 </param>
        private void ValidateToken(short token)
        {
            if (token == _version) { return; }

            throw new InvalidOperationException(
                "このSymphonyTaskは既に結果を回収されています。2回以上待つ場合はPreserve()の戻り値を使ってください。");
        }

        #endregion
    }

    /// <summary>
    ///     特定のasyncメソッドの状態を、値型のまま持つ完了状態。
    /// </summary>
    /// <typeparam name="TStateMachine"> コンパイラーが生成した状態の型。 </typeparam>
    /// <typeparam name="T"> 結果の型。 </typeparam>
    internal sealed class SymphonyTaskStateMachineBox<TStateMachine, T> : SymphonyTaskStateMachineBox<T>
        where TStateMachine : IAsyncStateMachine
    {
        #region 内部処理

        /// <summary> 一時的な集中で増えた分を持ち続けないための、asyncメソッドごとの保持数の上限。 </summary>
        private const int POOL_CAPACITY = 64;

        private static readonly Stack<SymphonyTaskStateMachineBox<TStateMachine, T>> Pool = new();

        private readonly Action _moveNext;
        private TStateMachine _stateMachine;

        /// <summary> 再開処理のデリゲートを1度だけ作る。 </summary>
        private SymphonyTaskStateMachineBox()
        {
            _moveNext = () => _stateMachine.MoveNext();
        }

        /// <inheritdoc />
        internal override Action MoveNextAction => _moveNext;

        /// <summary> プールから取り出す。空なら作る。 </summary>
        /// <returns> 完了前の状態のインスタンス。 </returns>
        internal static SymphonyTaskStateMachineBox<TStateMachine, T> Rent()
        {
            lock (Pool)
            {
                if (Pool.Count > 0) { return Pool.Pop(); }
            }

            return new SymphonyTaskStateMachineBox<TStateMachine, T>();
        }

        /// <summary> 中断したasyncメソッドの状態を受け取る。 </summary>
        /// <param name="stateMachine"> コンパイラーが生成した状態。 </param>
        internal void SetStateMachine(ref TStateMachine stateMachine) => _stateMachine = stateMachine;

        /// <inheritdoc />
        protected override void ReturnToPool()
        {
            _stateMachine = default;

            lock (Pool)
            {
                if (Pool.Count < POOL_CAPACITY) { Pool.Push(this); }
            }
        }

        #endregion
    }
}
