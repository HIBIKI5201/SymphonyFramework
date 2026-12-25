using System;
using System.Collections.Generic;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.SuiteModule
{
    /// <summary>
    ///     Suiteの追跡状態を、表示用の一覧として公開する。
    /// </summary>
    internal sealed class SuiteViewModel : IDisposable
    {
        #region 外部向けAPI

        /// <summary>
        ///     表示用の値を作るQueryを指定して生成する。
        /// </summary>
        /// <param name="query"> 表示用Dtoを生成し、変更を通知するQuery。 </param>
        /// <exception cref="ArgumentNullException"> queryがnullの場合。 </exception>
        internal SuiteViewModel(SuiteQuery query)
        {
            _query = query ?? throw new ArgumentNullException(nameof(query));
        }

        /// <summary> 追跡中のSuiteの表示用更新値一覧。 </summary>
        internal IReadOnlyList<SuiteDto> Blocks => _onBlocksChanged != null ? _latest : _query.GetDtos();

        /// <summary> 一覧の内容が変わったときに発行する。購読した時点では発行しない。 </summary>
        /// <remarks> 購読者がいる間だけQueryの通知を受け取り、一覧を組み立てる。 </remarks>
        internal event Action<IReadOnlyList<SuiteDto>> OnBlocksChanged
        {
            add
            {
                if (_isDisposed || value == null) { return; }

                if (_onBlocksChanged == null)
                {
                    _latest = _query.GetDtos();
                    _query.OnStateChanged += StateChangedHandler;
                }

                _onBlocksChanged += value;
            }
            remove
            {
                if (_onBlocksChanged == null) { return; }

                _onBlocksChanged -= value;
                if (_onBlocksChanged == null) { StopObserving(); }
            }
        }

        /// <summary>
        ///     Queryの購読と、このViewModelの購読者を解放する。
        /// </summary>
        public void Dispose()
        {
            if (_isDisposed) { return; }

            _isDisposed = true;
            _onBlocksChanged = null;
            StopObserving();
        }

        #endregion

        #region 内部処理

        private readonly SuiteQuery _query;

        private Action<IReadOnlyList<SuiteDto>> _onBlocksChanged;
        private IReadOnlyList<SuiteDto> _latest;
        private bool _isDisposed;

        /// <summary>
        ///     Queryの購読をやめ、保持している一覧を手放す。
        /// </summary>
        private void StopObserving()
        {
            _query.OnStateChanged -= StateChangedHandler;
            _latest = null;
        }

        /// <summary>
        ///     内容が変わった場合だけ、最新の一覧を購読者へ伝える。
        /// </summary>
        private void StateChangedHandler()
        {
            IReadOnlyList<SuiteDto> current = _query.GetDtos();
            if (HasSameContent(_latest, current)) { return; }

            _latest = current;

            // 1件の購読者の失敗で、残りの購読者とシーン処理を止めない。
            foreach (Delegate subscriber in _onBlocksChanged.GetInvocationList())
            {
                try
                {
                    ((Action<IReadOnlyList<SuiteDto>>)subscriber).Invoke(current);
                }
                catch (Exception exception)
                {
                    Logger.LogException(exception);
                }
            }
        }

        /// <summary>
        ///     2つの一覧が同じ順序と値を持つか判定する。
        /// </summary>
        /// <param name="left"> 左辺の一覧。 </param>
        /// <param name="right"> 右辺の一覧。 </param>
        /// <returns> 内容が同じ場合はtrue。 </returns>
        private static bool HasSameContent(
            IReadOnlyList<SuiteDto> left,
            IReadOnlyList<SuiteDto> right)
        {
            if (left.Count != right.Count) { return false; }

            for (int i = 0; i < left.Count; i++)
            {
                if (!left[i].Equals(right[i])) { return false; }
            }

            return true;
        }

        #endregion
    }
}
