using System;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.AttaccaModule
{
    /// <summary>
    ///     進行中のシーンの切り替えを、Viewが購読できる形で公開する。
    /// </summary>
    internal sealed class StrettoViewModel : IDisposable
    {
        #region 外部向けAPI

        /// <summary>
        ///     切り替えの状態を持つServiceを指定して生成する。
        /// </summary>
        /// <param name="service"> 切り替えの状態を持つService。 </param>
        /// <exception cref="ArgumentNullException"> serviceがnullの場合。 </exception>
        internal StrettoViewModel(CrossLoadService service)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
        }

        /// <summary> 進行中の切り替え。無い場合はnull。 </summary>
        internal StrettoInfo? Stretto =>
            _service.IsRunning ? LoadQuery.CreateInfo(_service.Current) : null;

        /// <summary> 切り替えの内容が変わったときに発行する。購読した時点では発行しない。 </summary>
        /// <remarks> 購読者がいる間だけServiceの通知を受け取り、表示用の値を作る。 </remarks>
        internal event Action<StrettoInfo?> OnStrettoChanged
        {
            add
            {
                if (_isDisposed || value == null) { return; }

                if (_onStrettoChanged == null) { _service.OnStateChanged += StateChangedHandler; }

                _onStrettoChanged += value;
            }
            remove
            {
                if (_onStrettoChanged == null) { return; }

                _onStrettoChanged -= value;
                if (_onStrettoChanged == null) { _service.OnStateChanged -= StateChangedHandler; }
            }
        }

        /// <summary>
        ///     Serviceの購読と、このViewModelの購読者を解放する。
        /// </summary>
        public void Dispose()
        {
            if (_isDisposed) { return; }

            _isDisposed = true;
            _onStrettoChanged = null;
            _service.OnStateChanged -= StateChangedHandler;
        }

        #endregion

        #region 内部処理

        private readonly CrossLoadService _service;

        private Action<StrettoInfo?> _onStrettoChanged;
        private bool _isDisposed;

        /// <summary>
        ///     現在の切り替えを購読者へ伝える。
        /// </summary>
        private void StateChangedHandler()
        {
            StrettoInfo? current = Stretto;

            // 1件の購読者の失敗で、残りの購読者とシーン処理を止めない。
            foreach (Delegate subscriber in _onStrettoChanged.GetInvocationList())
            {
                try
                {
                    ((Action<StrettoInfo?>)subscriber).Invoke(current);
                }
                catch (Exception exception)
                {
                    Logger.LogException(exception);
                }
            }
        }

        #endregion
    }
}
