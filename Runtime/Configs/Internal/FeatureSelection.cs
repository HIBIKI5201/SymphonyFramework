using System;
using System.Collections.Generic;

namespace SymphonyFramework.Config
{
    /// <summary>
    ///     有効なRuntimeモジュールの組を表す。
    /// </summary>
    /// <remarks>
    ///     Unity APIへ触れず、セットアップウィンドウとRuntimeのOrchestratorが同じ選択の読み方を共有するために置く。
    /// </remarks>
    internal sealed class FeatureSelection
    {
        #region 外部向けAPI

        /// <summary> 全モジュールを列挙順に返す。 </summary>
        internal static IReadOnlyList<FeatureKindEnum> AllKinds => _allKinds;

        /// <summary>
        ///     全モジュールが有効な組を生成する。
        /// </summary>
        /// <returns> 全モジュールが有効な組。 </returns>
        internal static FeatureSelection CreateAll()
        {
            FeatureSelection selection = new();
            for (int i = 0; i < _allKinds.Length; i++)
            {
                selection._enabled.Add(_allKinds[i]);
            }

            return selection;
        }

        /// <summary>
        ///     全モジュールが無効な組を生成する。
        /// </summary>
        /// <returns> 全モジュールが無効な組。 </returns>
        internal static FeatureSelection CreateNone() => new();

        /// <summary>
        ///     設定アセットから有効なモジュールの組を生成する。
        /// </summary>
        /// <remarks>
        ///     設定アセットが無い場合は、導入前からの挙動を保つため全モジュールを有効として扱う。
        /// </remarks>
        /// <param name="config"> 読み取る設定。nullの場合は全モジュール有効。 </param>
        /// <returns> 設定に従う組。 </returns>
        internal static FeatureSelection FromConfig(FeatureConfig config)
        {
            if (config == null) { return CreateAll(); }

            FeatureSelection selection = new();
            for (int i = 0; i < _allKinds.Length; i++)
            {
                if (config.IsEnabled(_allKinds[i])) { selection._enabled.Add(_allKinds[i]); }
            }

            return selection;
        }

        /// <summary>
        ///     指定モジュールが有効かを返す。
        /// </summary>
        /// <param name="kind"> 対象のモジュール。 </param>
        /// <returns> 有効な場合はtrue。 </returns>
        internal bool IsEnabled(FeatureKindEnum kind) => _enabled.Contains(kind);

        /// <summary>
        ///     指定モジュールの有効状態を変更する。
        /// </summary>
        /// <param name="kind"> 対象のモジュール。 </param>
        /// <param name="isEnabled"> 適用する有効状態。 </param>
        internal void SetEnabled(FeatureKindEnum kind, bool isEnabled)
        {
            if (isEnabled) { _enabled.Add(kind); }
            else { _enabled.Remove(kind); }
        }

        #endregion

        #region 内部処理

        private static readonly FeatureKindEnum[] _allKinds =
            (FeatureKindEnum[])Enum.GetValues(typeof(FeatureKindEnum));

        private readonly HashSet<FeatureKindEnum> _enabled = new();

        /// <summary>
        ///     空の組を生成する。
        /// </summary>
        private FeatureSelection() { }

        #endregion
    }
}
