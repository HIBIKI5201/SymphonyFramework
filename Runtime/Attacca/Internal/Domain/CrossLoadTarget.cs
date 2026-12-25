using System;
using System.Collections.Generic;

using SymphonyFramework.SuiteModule;

namespace SymphonyFramework.AttaccaModule
{
    /// <summary>
    ///     切り替えの前か次にあたる、シーン1つまたはSuite1つを表す。
    /// </summary>
    /// <remarks> Unityオブジェクトへの参照を持たせず、Suiteは名前と識別番号で表す。 </remarks>
    internal readonly struct CrossLoadTarget
    {
        #region 外部向けAPI

        /// <summary>
        ///     シーン1つを対象にする。
        /// </summary>
        /// <param name="movimento"> 対象のシーン。 </param>
        internal CrossLoadTarget(Movimento movimento)
        {
            IsSuite = false;
            Movimento = movimento;
            SuiteName = null;
            AssetInstanceId = 0UL;
            Entries = Array.Empty<SuiteEntry>();
        }

        /// <summary>
        ///     Suite1つを対象にする。
        /// </summary>
        /// <param name="suiteName"> Suite名。 </param>
        /// <param name="assetInstanceId"> 由来するアセットの識別番号。 </param>
        /// <param name="entries"> Suiteが持つエントリ一覧。 </param>
        internal CrossLoadTarget(
            string suiteName,
            ulong assetInstanceId,
            IReadOnlyList<SuiteEntry> entries)
        {
            IsSuite = true;
            Movimento = default;
            SuiteName = suiteName;
            AssetInstanceId = assetInstanceId;
            Entries = entries;
        }

        /// <summary> Suiteを対象にしているか。 </summary>
        internal bool IsSuite { get; }

        /// <summary> 対象のシーン。Suiteの場合は既定値。 </summary>
        internal Movimento Movimento { get; }

        /// <summary> Suite名。シーンの場合はnull。 </summary>
        internal string SuiteName { get; }

        /// <summary> 由来するアセットの識別番号。シーンの場合は0。 </summary>
        internal ulong AssetInstanceId { get; }

        /// <summary> Suiteが持つエントリ一覧。シーンの場合は空。 </summary>
        internal IReadOnlyList<SuiteEntry> Entries { get; }

        #endregion
    }
}
