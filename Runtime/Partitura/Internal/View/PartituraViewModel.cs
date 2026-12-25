using System;
using System.Collections.Generic;

using SymphonyFramework.Debugger;

namespace SymphonyFramework.PartituraModule
{
    /// <summary>
    ///     Partituraの登録一覧を、表示用の値として公開する。
    /// </summary>
    /// <remarks>
    ///     一覧の構築は並べ替えとObject名の取得を伴うため、購読者がいる間だけ状態変更に追従する。
    ///     購読者がいない間は、一覧を読んだときにだけ構築する。
    /// </remarks>
    internal sealed class PartituraViewModel : IDisposable
    {
        #region 外部向けAPI

        /// <summary>
        ///     更新値の取得元を指定してViewModelを生成する。
        /// </summary>
        /// <param name="presenter"> 状態変更と更新値を渡すPresenter。 </param>
        internal PartituraViewModel(PartituraPresenter presenter)
        {
            _presenter = presenter ?? throw new ArgumentNullException(nameof(presenter));
            _addItem = AddItem;
        }

        /// <summary> 登録一覧の内容が変わったときに、新しい一覧を通知する。 </summary>
        /// <remarks> 購読した時点では通知しない。現在値は <see cref="Registrations" /> から読む。 </remarks>
        internal event Action<IReadOnlyList<PartituraViewItem>> OnRegistrationsChanged
        {
            add
            {
                if (_isDisposed || value == null) { return; }

                // 最初の購読者が現れた時点の一覧を基準にし、以後の変更だけを通知する。
                if (_onRegistrationsChanged == null)
                {
                    Refresh();
                    _presenter.StartObserving(StateChangedHandler);
                }

                _onRegistrationsChanged += value;
            }
            remove
            {
                if (_onRegistrationsChanged == null) { return; }

                _onRegistrationsChanged -= value;

                // 最後の購読者がいなくなったら、状態変更への追従を止める。
                if (_onRegistrationsChanged == null) { _presenter.StopObserving(StateChangedHandler); }
            }
        }

        /// <summary> 登録中Serviceの表示用一覧。取得後に内容は変わらない。 </summary>
        internal IReadOnlyList<PartituraViewItem> Registrations
        {
            get
            {
                // 購読者がいる間は常に最新のため、いないときだけ読み取り時に構築する。
                if (!_isDisposed && _onRegistrationsChanged == null) { Refresh(); }

                return _registrations;
            }
        }

        /// <summary>
        ///     状態変更の監視を終え、購読をすべて解除する。
        /// </summary>
        public void Dispose()
        {
            if (_isDisposed) { return; }

            _isDisposed = true;
            _presenter.StopObserving(StateChangedHandler);
            _onRegistrationsChanged = null;
        }

        #endregion

        #region 内部処理

        private readonly PartituraPresenter _presenter;
        private readonly PartituraDtoHandler _addItem;
        private readonly List<PartituraViewItem> _buffer = new();

        private Action<IReadOnlyList<PartituraViewItem>> _onRegistrationsChanged;
        private IReadOnlyList<PartituraViewItem> _registrations = Array.AsReadOnly(Array.Empty<PartituraViewItem>());
        private bool _isDisposed;

        /// <summary>
        ///     状態変更を一覧へ反映し、内容が変わった場合だけ通知する。
        /// </summary>
        private void StateChangedHandler()
        {
            if (!Refresh()) { return; }

            // 表示側の失敗で、登録や解除の処理と他の購読者を止めない。
            IReadOnlyList<PartituraViewItem> registrations = _registrations;
            foreach (Delegate handler in _onRegistrationsChanged.GetInvocationList())
            {
                try
                {
                    ((Action<IReadOnlyList<PartituraViewItem>>)handler)(registrations);
                }
                catch (Exception exception)
                {
                    Logger.LogException(exception);
                }
            }
        }

        /// <summary>
        ///     現在の登録から一覧を作り直す。
        /// </summary>
        /// <returns> 内容が変わった場合はtrue。 </returns>
        private bool Refresh()
        {
            _buffer.Clear();
            _presenter.PushDtos(_addItem);
            if (HasSameItems()) { return false; }

            // 渡した一覧が後から変わらないよう、変わったときだけ新しい配列へ写す。
            _registrations = Array.AsReadOnly(_buffer.ToArray());
            return true;
        }

        /// <summary>
        ///     更新値1件を作業用の一覧へ写し取る。
        /// </summary>
        /// <param name="dto"> 受け取った更新値。 </param>
        private void AddItem(in PartituraDto dto) => _buffer.Add(new PartituraViewItem(in dto));

        /// <summary>
        ///     作業用の一覧が、公開中の一覧と同じ順序と値を持つか判定する。
        /// </summary>
        /// <returns> 内容が同じ場合はtrue。 </returns>
        private bool HasSameItems()
        {
            if (_buffer.Count != _registrations.Count) { return false; }

            for (int i = 0; i < _buffer.Count; i++)
            {
                if (!_buffer[i].Equals(_registrations[i])) { return false; }
            }

            return true;
        }

        #endregion
    }
}
