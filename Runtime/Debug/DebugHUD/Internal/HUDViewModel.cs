#if UNITY_EDITOR || DEVELOPMENT_BUILD || SymphonyDebug
using System;

namespace SymphonyFramework.Debugger
{
    /// <summary> Debug HUDの表示用の値を保持し、変化を通知する。 </summary>
    internal sealed class HUDViewModel : IDisposable
    {
        #region 外部向けAPI

        /// <summary> 表示用の値が変わったときに、新しい値を渡して通知する。購読した時点では通知しない。 </summary>
        internal event Action<HUDDto> OnStateChanged;

        /// <summary> Debug HUDの表示用の値。未初期化の間は既定値。 </summary>
        internal HUDDto State { get; private set; }

        /// <summary> 最新の表示値を反映する。同じ値なら通知しない。 </summary>
        /// <param name="state"> 最新の表示値。 </param>
        /// <exception cref="ObjectDisposedException"> 破棄後に呼び出した場合。 </exception>
        internal void SetState(HUDDto state)
        {
            if (_isDisposed) { throw new ObjectDisposedException(nameof(HUDViewModel)); }

            if (State == state) { return; }

            State = state;

            // 表示側の失敗で、HUDの操作そのものを失敗させない。
            try
            {
                OnStateChanged?.Invoke(state);
            }
            catch (Exception exception)
            {
                Logger.LogException(exception);
            }
        }

        /// <summary> すべての購読を解除し、以後の更新を拒否する。 </summary>
        public void Dispose()
        {
            _isDisposed = true;
            OnStateChanged = null;
        }

        #endregion

        #region 内部処理

        private bool _isDisposed;

        #endregion
    }
}
#endif
