using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SymphonyFramework.Utility
{
    /// <summary> <see cref="SymphonyTask" />をawaitできるようにする。コンパイラーが使うため、直接呼ばない。 </summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public readonly struct SymphonyTaskAwaiter : ICriticalNotifyCompletion
    {
        #region 外部向けAPI

        /// <summary> 待たずに続けられるか。 </summary>
        public bool IsCompleted => _task.IsCompleted;

        /// <summary> 結果を回収する。失敗とキャンセルは例外で通知する。 </summary>
        public void GetResult() => _task.GetResult();

        /// <inheritdoc />
        public void OnCompleted(Action continuation) => _task.OnCompleted(continuation);

        /// <inheritdoc />
        public void UnsafeOnCompleted(Action continuation) => _task.OnCompleted(continuation);

        #endregion

        #region 内部処理

        private readonly SymphonyTask _task;

        /// <summary> 待つタスクを受け取る。 </summary>
        /// <param name="task"> 待つタスク。 </param>
        internal SymphonyTaskAwaiter(SymphonyTask task) => _task = task;

        #endregion
    }

    /// <summary> <see cref="SymphonyTask{T}" />をawaitできるようにする。コンパイラーが使うため、直接呼ばない。 </summary>
    /// <typeparam name="T"> 結果の型。 </typeparam>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public readonly struct SymphonyTaskAwaiter<T> : ICriticalNotifyCompletion
    {
        #region 外部向けAPI

        /// <summary> 待たずに続けられるか。 </summary>
        public bool IsCompleted => _task.IsCompleted;

        /// <summary> 結果を回収する。失敗とキャンセルは例外で通知する。 </summary>
        /// <returns> 処理の結果。 </returns>
        public T GetResult() => _task.GetResult();

        /// <inheritdoc />
        public void OnCompleted(Action continuation) => _task.OnCompleted(continuation);

        /// <inheritdoc />
        public void UnsafeOnCompleted(Action continuation) => _task.OnCompleted(continuation);

        #endregion

        #region 内部処理

        private readonly SymphonyTask<T> _task;

        /// <summary> 待つタスクを受け取る。 </summary>
        /// <param name="task"> 待つタスク。 </param>
        internal SymphonyTaskAwaiter(SymphonyTask<T> task) => _task = task;

        #endregion
    }
}
