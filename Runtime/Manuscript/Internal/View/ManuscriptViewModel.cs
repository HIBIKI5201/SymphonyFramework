using System;
using System.Collections.Generic;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.ManuscriptModule
{
    /// <summary>
    ///     セーブデータの状態変更を、表示用の一覧と変更通知へ変換する。
    /// </summary>
    internal sealed class ManuscriptViewModel : IDisposable
    {
        #region 外部向けAPI

        /// <summary>
        ///     Queryと状態変更元Serviceを指定して生成する。
        /// </summary>
        /// <param name="query"> 表示用Dtoを生成するQuery。 </param>
        /// <param name="service"> 状態変更eventを発行するService。 </param>
        internal ManuscriptViewModel(ManuscriptQuery query, ManuscriptService service)
        {
            // 表示値の生成元と更新通知元が欠けたViewModelは成立しないため、生成時に拒否する。
            _query = query ?? throw new ArgumentNullException(nameof(query));
            _service = service ?? throw new ArgumentNullException(nameof(service));

            // 以後の変更と比較できるよう、生成時点の一覧と版番号を揃えて保持する。
            _version = _query.Version;
            Entries = _query.GetDtos();

            // Serviceの論理更新ごとに表示スナップショットを再生成する。
            _service.OnStateChanged += StateChangedHandler;
        }

        /// <summary> <see cref="Entries"/>が変わったときに、新しい一覧を渡して発行される。 </summary>
        /// <remarks> 購読した時点では発行しない。購読側は、購読後に現在の一覧を反映する。 </remarks>
        internal event Action<IReadOnlyList<ManuscriptDto>> OnEntriesChanged;

        /// <summary> キャッシュ済みエントリの表示用一覧。 </summary>
        internal IReadOnlyList<ManuscriptDto> Entries { get; private set; }

        /// <summary>
        ///     Service eventの購読と、購読者への参照を解除する。
        /// </summary>
        public void Dispose()
        {
            // 解除済みのeventを重ねて操作せず、複数回の破棄を同じ結果にする。
            if (_isDisposed) { return; }

            // 再入を拒否してから購読を解除し、破棄後の通知を止める。
            _isDisposed = true;
            _service.OnStateChanged -= StateChangedHandler;
            OnEntriesChanged = null;
        }

        #endregion

        #region 内部処理

        private readonly ManuscriptQuery _query;
        private readonly ManuscriptService _service;

        private int _version;
        private bool _isDisposed;

        /// <summary>
        ///     Serviceの状態変更を最新Dto一覧へ反映する。
        /// </summary>
        private void StateChangedHandler()
        {
            // I/Oを行わず、現在のRegistryだけから表示値を作る。
            int version = _query.Version;
            IReadOnlyList<ManuscriptDto> entries = _query.GetDtos();

            // 表示値もインスタンスも変わらない操作では、購読側の再描画を起こさない。
            if (version == _version && HasSameEntries(Entries, entries)) { return; }

            _version = version;
            Entries = entries;

            try
            {
                OnEntriesChanged?.Invoke(entries);
            }
            catch (Exception exception)
            {
                // 表示側の失敗をセーブデータの操作へ伝播させず、診断可能なログだけを残す。
                Logger.LogException(exception);
            }
        }

        /// <summary>
        ///     2つのDto一覧が同じ順序と値を持つか判定する。
        /// </summary>
        /// <param name="left"> 左辺の一覧。 </param>
        /// <param name="right"> 右辺の一覧。 </param>
        /// <returns> 内容が同じ場合はtrue。 </returns>
        private static bool HasSameEntries(
            IReadOnlyList<ManuscriptDto> left,
            IReadOnlyList<ManuscriptDto> right)
        {
            // 件数が違う一覧は同じ表示内容にならない。
            if (left.Count != right.Count) { return false; }

            // Queryが保証する順序を前提に、対応するDtoを先頭から比較する。
            for (int i = 0; i < left.Count; i++)
            {
                if (!left[i].Equals(right[i])) { return false; }
            }

            return true;
        }

        #endregion
    }
}
