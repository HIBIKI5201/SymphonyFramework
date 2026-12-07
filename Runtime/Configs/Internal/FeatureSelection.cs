using System;
using System.Collections.Generic;

namespace SymphonyFramework.Config
{
    /// <summary>
    ///     有効なRuntimeモジュールの組と、モジュール間の依存の解決を表す。
    /// </summary>
    /// <remarks>
    ///     Unity APIへ触れず、セットアップウィンドウとRuntimeのOrchestratorが同じ依存規則を共有するために置く。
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
        /// <returns> 依存を解決済みの組。 </returns>
        internal static FeatureSelection FromConfig(FeatureConfig config)
        {
            if (config == null) { return CreateAll(); }

            FeatureSelection selection = new();
            for (int i = 0; i < _allKinds.Length; i++)
            {
                if (config.IsEnabled(_allKinds[i])) { selection._enabled.Add(_allKinds[i]); }
            }

            // 手で編集されたアセットでも、依存先の無いモジュールだけが初期化されないよう正規化する。
            selection.Normalize();
            return selection;
        }

        /// <summary>
        ///     指定モジュールが必要とするモジュールを返す。
        /// </summary>
        /// <param name="kind"> 対象のモジュール。 </param>
        /// <returns> 依存先のモジュール。無い場合は空。 </returns>
        internal static IReadOnlyList<FeatureKindEnum> GetRequirements(FeatureKindEnum kind)
        {
            return kind switch
            {
                FeatureKindEnum.Suite => _suiteRequirements,
                _ => Array.Empty<FeatureKindEnum>(),
            };
        }

        /// <summary>
        ///     指定モジュールが有効かを返す。
        /// </summary>
        /// <param name="kind"> 対象のモジュール。 </param>
        /// <returns> 有効な場合はtrue。 </returns>
        internal bool IsEnabled(FeatureKindEnum kind) => _enabled.Contains(kind);

        /// <summary>
        ///     指定モジュールの有効状態を変更し、依存関係を保つよう他のモジュールも連動させる。
        /// </summary>
        /// <remarks>
        ///     有効にする場合は依存先も有効にし、無効にする場合はそれを必要とするモジュールも無効にする。
        /// </remarks>
        /// <param name="kind"> 対象のモジュール。 </param>
        /// <param name="isEnabled"> 適用する有効状態。 </param>
        internal void SetEnabled(FeatureKindEnum kind, bool isEnabled)
        {
            if (isEnabled)
            {
                EnableWithRequirements(kind);
                return;
            }

            DisableWithDependents(kind);
        }

        /// <summary>
        ///     依存先が無効なモジュールを無効にする。
        /// </summary>
        internal void Normalize()
        {
            // 依存の連鎖に備え、変化が無くなるまで繰り返す。
            bool hasChanged = true;
            while (hasChanged)
            {
                hasChanged = false;
                for (int i = 0; i < _allKinds.Length; i++)
                {
                    FeatureKindEnum kind = _allKinds[i];
                    if (!_enabled.Contains(kind) || HasAllRequirements(kind)) { continue; }

                    _enabled.Remove(kind);
                    hasChanged = true;
                }
            }
        }

        #endregion

        #region 内部処理

        private static readonly FeatureKindEnum[] _allKinds =
            (FeatureKindEnum[])Enum.GetValues(typeof(FeatureKindEnum));

        private static readonly FeatureKindEnum[] _suiteRequirements =
        {
            FeatureKindEnum.Attacca,
        };

        private readonly HashSet<FeatureKindEnum> _enabled = new();

        /// <summary>
        ///     空の組を生成する。
        /// </summary>
        private FeatureSelection() { }

        /// <summary>
        ///     指定モジュールの依存先がすべて有効かを返す。
        /// </summary>
        private bool HasAllRequirements(FeatureKindEnum kind)
        {
            IReadOnlyList<FeatureKindEnum> requirements = GetRequirements(kind);
            for (int i = 0; i < requirements.Count; i++)
            {
                if (!_enabled.Contains(requirements[i])) { return false; }
            }

            return true;
        }

        /// <summary>
        ///     指定モジュールと、その依存先を再帰的に有効にする。
        /// </summary>
        private void EnableWithRequirements(FeatureKindEnum kind)
        {
            if (!_enabled.Add(kind)) { return; }

            IReadOnlyList<FeatureKindEnum> requirements = GetRequirements(kind);
            for (int i = 0; i < requirements.Count; i++)
            {
                EnableWithRequirements(requirements[i]);
            }
        }

        /// <summary>
        ///     指定モジュールと、それを必要とするモジュールを再帰的に無効にする。
        /// </summary>
        private void DisableWithDependents(FeatureKindEnum kind)
        {
            if (!_enabled.Remove(kind)) { return; }

            for (int i = 0; i < _allKinds.Length; i++)
            {
                FeatureKindEnum candidate = _allKinds[i];
                IReadOnlyList<FeatureKindEnum> requirements = GetRequirements(candidate);
                for (int j = 0; j < requirements.Count; j++)
                {
                    if (requirements[j] == kind)
                    {
                        DisableWithDependents(candidate);
                        break;
                    }
                }
            }
        }

        #endregion
    }
}
