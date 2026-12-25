using System;

using SymphonyFramework.Core;

namespace SymphonyFramework.AttaccaModule
{
    /// <summary>
    ///     進行中のシーンの切り替えを、Viewが購読できる形で公開する。
    /// </summary>
    internal sealed class StrettoViewModel : IDisposable
    {
        #region 外部向けAPI

        /// <summary>
        ///     変更通知元を指定して購読を開始する。
        /// </summary>
        /// <param name="service"> 切り替えの状態を持つService。 </param>
        /// <exception cref="ArgumentNullException"> serviceがnullの場合。 </exception>
        internal StrettoViewModel(CrossLoadService service)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _stretto = new ReactiveProperty<StrettoInfo?>(CreateSnapshot());
            _service.OnStateChanged += StateChangedHandler;
        }

        /// <summary> 進行中の切り替え。無い場合はnull。 </summary>
        internal IReadOnlyReactiveProperty<StrettoInfo?> Stretto => _stretto;

        /// <summary>
        ///     購読と表示状態を解放する。
        /// </summary>
        public void Dispose()
        {
            if (_isDisposed) { return; }

            _isDisposed = true;
            _service.OnStateChanged -= StateChangedHandler;
            _stretto.Dispose();
        }

        #endregion

        #region 内部処理

        private readonly CrossLoadService _service;
        private readonly ReactiveProperty<StrettoInfo?> _stretto;

        private bool _isDisposed;

        /// <summary>
        ///     切り替えの変化を表示状態へ反映する。
        /// </summary>
        private void StateChangedHandler() => _stretto.SetValue(CreateSnapshot());

        /// <summary>
        ///     現在の切り替えから、不変なスナップショットを作る。
        /// </summary>
        /// <returns> 進行中の切り替え。無い場合はnull。 </returns>
        private StrettoInfo? CreateSnapshot() =>
            _service.IsRunning ? LoadQuery.CreateInfo(_service.Current) : null;

        #endregion
    }
}
