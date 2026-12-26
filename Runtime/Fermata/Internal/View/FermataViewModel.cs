using System;

using SymphonyFramework.Debugger;

namespace SymphonyFramework.FermataModule
{
    /// <summary>
    ///     ポーズ機構の状態変更を表示用の値へ変換して公開する。
    /// </summary>
    /// <remarks>
    ///     **購読者が居る間だけServiceの通知へ接続する。** 表示していないときは、
    ///     対象の登録や解除のたびに表示用の値を組み立てない。
    /// </remarks>
    internal sealed class FermataViewModel : IDisposable
    {
        #region 外部向けAPI

        /// <summary>
        ///     Queryと状態変更元Serviceを指定して生成する。
        /// </summary>
        /// <param name="query"> 表示用Dtoを生成するQuery。 </param>
        /// <param name="service"> 状態変更eventを発行するService。 </param>
        internal FermataViewModel(FermataQuery query, FermataService service)
        {
            // 表示値の取得元と更新通知元が欠けたViewModelを生成させない。
            _query = query ?? throw new ArgumentNullException(nameof(query));
            _service = service ?? throw new ArgumentNullException(nameof(service));
        }

        /// <summary> 表示用の値が変化したときに、新しい値を通知する。 </summary>
        /// <remarks> 購読した時点では通知しない。現在値は<see cref="State"/>から読み取る。 </remarks>
        internal event Action<FermataDto> OnStateChanged
        {
            add
            {
                if (_isDisposed || value == null) { return; }

                if (_stateChanged == null)
                {
                    // 接続前の変化は通知しないため、接続した時点の値を比較の基準にする。
                    _state = _query.GetDto();
                    _service.OnStateChanged += StateChangedHandler;
                }

                _stateChanged += value;
            }
            remove
            {
                if (_stateChanged == null) { return; }

                _stateChanged -= value;
                if (_stateChanged == null) { _service.OnStateChanged -= StateChangedHandler; }
            }
        }

        /// <summary> ポーズ機構の表示用の現在値。 </summary>
        /// <remarks> 購読者が居ない間は、読み取るたびに組み立てる。破棄後は空の値を返す。 </remarks>
        internal FermataDto State
        {
            get
            {
                if (_isDisposed) { return new FermataDto(false, 0); }

                return IsObserving ? _state : _query.GetDto();
            }
        }

        /// <summary> Serviceの通知へ接続しているかどうか。 </summary>
        internal bool IsObserving => _stateChanged != null;

        /// <summary>
        ///     Service eventの購読と、表示側の購読を解除する。
        /// </summary>
        public void Dispose()
        {
            if (_isDisposed) { return; }

            _isDisposed = true;
            _service.OnStateChanged -= StateChangedHandler;
            _stateChanged = null;
        }

        #endregion

        #region 内部処理

        private readonly FermataQuery _query;
        private readonly FermataService _service;

        private Action<FermataDto> _stateChanged;
        private FermataDto _state;
        private bool _isDisposed;

        /// <summary>
        ///     Serviceの状態変更を最新の表示値へ反映し、変化したときだけ通知する。
        /// </summary>
        private void StateChangedHandler()
        {
            if (_stateChanged == null) { return; }

            FermataDto state = _query.GetDto();
            if (_state.Equals(state)) { return; }

            _state = state;
            foreach (Delegate subscriber in _stateChanged.GetInvocationList())
            {
                try
                {
                    ((Action<FermataDto>)subscriber).Invoke(state);
                }
                catch (Exception exception)
                {
                    // 表示側の失敗を、残りの表示とゲーム側のポーズ処理へ波及させない。
                    Logger.LogException(exception);
                }
            }
        }

        #endregion
    }
}
