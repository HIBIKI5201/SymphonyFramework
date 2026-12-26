using System;
using System.Collections.Generic;

namespace SymphonyFramework.SuiteModule
{
    /// <summary>
    ///     アセットに書かれたエントリ一覧を、ロードに必要な値へ変換する契約。
    /// </summary>
    internal interface ISuiteEntryReader
    {
        #region 外部向けAPI

        /// <summary>
        ///     エントリ一覧から依存順の実行層を作る。
        /// </summary>
        /// <param name="entries"> ブロックが持つエントリ一覧。 </param>
        /// <param name="layers"> 依存順に並んだ実行層。失敗時は空。 </param>
        /// <param name="errorDescriptions"> 検出した全異常の説明。成功時は空。 </param>
        /// <returns> 実行層を作れた場合はtrue。 </returns>
        /// <exception cref="ArgumentNullException"> entriesがnullの場合。 </exception>
        /// <exception cref="ArgumentException"> entriesが空の場合。 </exception>
        bool TryCreateLayers(
            IReadOnlyList<SuiteEntry> entries,
            out IReadOnlyList<IReadOnlyList<string>> layers,
            out IReadOnlyList<string> errorDescriptions);

        /// <summary>
        ///     シーン名ごとのActive Scene選択の優先度を読み取る。
        /// </summary>
        /// <param name="entries"> ブロックが持つエントリ一覧。 </param>
        /// <returns> シーン名から優先度への対応。 </returns>
        /// <exception cref="ArgumentNullException"> entriesがnullの場合。 </exception>
        IReadOnlyDictionary<string, int> ReadPriorities(IReadOnlyList<SuiteEntry> entries);

        /// <summary>
        ///     ブロックのアンロードでも残すシーン名を読み取る。
        /// </summary>
        /// <param name="entries"> ブロックが持つエントリ一覧。 </param>
        /// <returns> 残す対象のシーン名。 </returns>
        /// <exception cref="ArgumentNullException"> entriesがnullの場合。 </exception>
        IReadOnlyCollection<string> ReadPersistentSceneNames(IReadOnlyList<SuiteEntry> entries);

        #endregion
    }
}
