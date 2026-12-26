using System;
using System.Collections.Generic;

namespace SymphonyFramework.SuiteModule
{
    /// <summary>
    ///     Authoringのエントリ一覧を検証し、依存順の実行層へ変換する。
    /// </summary>
    /// <remarks>
    ///     <see cref="SuiteAsset" /> ではなくエントリ一覧を受け取るため、
    ///     Unityアセットを作らずに単体テストできる。
    /// </remarks>
    internal sealed class SuiteEntryReader : ISuiteEntryReader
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
        public bool TryCreateLayers(
            IReadOnlyList<SuiteEntry> entries,
            out IReadOnlyList<IReadOnlyList<string>> layers,
            out IReadOnlyList<string> errorDescriptions)
        {
            // 一覧そのものの欠落と空は、アセットの記述内容ではなく呼び出し契約の違反として扱う。
            if (entries == null) { throw new ArgumentNullException(nameof(entries)); }
            if (entries.Count == 0)
            {
                throw new ArgumentException("エントリを1件以上指定してください。", nameof(entries));
            }

            List<string> descriptions = new();

            // シーン名が空のエントリはグラフのノードにできないため、除いたうえで異常として報告する。
            List<string> nodeIds = new(entries.Count);
            for (int index = 0; index < entries.Count; index++)
            {
                SuiteEntry entry = entries[index];
                if (entry == null || string.IsNullOrWhiteSpace(entry.SceneName))
                {
                    descriptions.Add($"{index}番目のエントリにシーン名がありません。");
                    continue;
                }

                nodeIds.Add(entry.SceneName);
            }

            // 依存名が空の要素も辺にできないため、同じく除いて報告する。
            List<SuiteEdge> edges = new();
            for (int index = 0; index < entries.Count; index++)
            {
                SuiteEntry entry = entries[index];
                if (entry == null || string.IsNullOrWhiteSpace(entry.SceneName)) { continue; }

                IReadOnlyList<string> dependencies = entry.DependsOn;
                for (int dependencyIndex = 0; dependencyIndex < dependencies.Count; dependencyIndex++)
                {
                    string dependency = dependencies[dependencyIndex];
                    if (string.IsNullOrWhiteSpace(dependency))
                    {
                        descriptions.Add($"シーン {entry.SceneName} の依存に空の要素があります。");
                        continue;
                    }

                    // Authoringの「先にロードするシーン」を、Domainの先行→後続の辺へ写す。
                    edges.Add(new SuiteEdge(dependency, entry.SceneName));
                }
            }

            // 有効なノードが1つも無い場合、Plannerへ渡しても追加の情報が得られない。
            if (nodeIds.Count == 0)
            {
                layers = Array.Empty<IReadOnlyList<string>>();
                errorDescriptions = descriptions.AsReadOnly();
                return false;
            }

            SuitePlanResult result = SuiteGraphPlanner.Plan(nodeIds, edges);
            foreach (SuitePlanError error in result.Errors)
            {
                descriptions.Add(Describe(error));
            }

            // シーン名の異常だけがある場合もグラフは成功し得るため、説明の有無で最終判定する。
            if (descriptions.Count > 0)
            {
                layers = Array.Empty<IReadOnlyList<string>>();
                errorDescriptions = descriptions.AsReadOnly();
                return false;
            }

            layers = result.Layers;
            errorDescriptions = Array.Empty<string>();
            return true;
        }

        /// <summary>
        ///     シーン名ごとのActive Scene選択の優先度を読み取る。
        /// </summary>
        /// <param name="entries"> ブロックが持つエントリ一覧。 </param>
        /// <returns> シーン名から優先度への対応。 </returns>
        /// <exception cref="ArgumentNullException"> entriesがnullの場合。 </exception>
        public IReadOnlyDictionary<string, int> ReadPriorities(
            IReadOnlyList<SuiteEntry> entries)
        {
            if (entries == null) { throw new ArgumentNullException(nameof(entries)); }

            Dictionary<string, int> priorities = new(StringComparer.Ordinal);
            for (int index = 0; index < entries.Count; index++)
            {
                SuiteEntry entry = entries[index];
                if (entry == null || string.IsNullOrWhiteSpace(entry.SceneName)) { continue; }

                // 重複エントリは検証で弾かれるため、ここでは先に現れた値を採用する。
                if (!priorities.ContainsKey(entry.SceneName))
                {
                    priorities.Add(entry.SceneName, entry.Priority);
                }
            }

            return priorities;
        }

        /// <summary>
        ///     ブロックのアンロードでも残すシーン名を読み取る。
        /// </summary>
        /// <param name="entries"> ブロックが持つエントリ一覧。 </param>
        /// <returns> 残す対象のシーン名。 </returns>
        /// <exception cref="ArgumentNullException"> entriesがnullの場合。 </exception>
        public IReadOnlyCollection<string> ReadPersistentSceneNames(
            IReadOnlyList<SuiteEntry> entries)
        {
            if (entries == null) { throw new ArgumentNullException(nameof(entries)); }

            HashSet<string> sceneNames = new(StringComparer.Ordinal);
            for (int index = 0; index < entries.Count; index++)
            {
                SuiteEntry entry = entries[index];
                if (entry == null || string.IsNullOrWhiteSpace(entry.SceneName)) { continue; }
                if (entry.IsPersistent) { sceneNames.Add(entry.SceneName); }
            }

            return sceneNames;
        }

        /// <summary>
        ///     依存グラフの異常を、利用側が読める説明へ変換する。
        /// </summary>
        /// <param name="error"> 変換する異常。 </param>
        /// <returns> 異常の説明。 </returns>
        internal static string Describe(SuitePlanError error)
        {
            string nodeIds = string.Join(", ", error.NodeIds);

            // 種別ごとに、何が問題でどう直すかが1行で分かる文にする。
            return error.Kind switch
            {
                SuitePlanErrorEnum.DuplicateNode =>
                    $"シーン {nodeIds} が複数のエントリに登録されています。重複を取り除いてください。",
                SuitePlanErrorEnum.SelfDependency =>
                    $"シーン {nodeIds} が自分自身へ依存しています。依存から取り除いてください。",
                SuitePlanErrorEnum.MissingReference =>
                    $"シーン {nodeIds} はこのブロックのエントリに存在しません。エントリへ追加するか依存から取り除いてください。",
                SuitePlanErrorEnum.CyclicDependency =>
                    $"シーン {nodeIds} が循環依存しています。依存のどれかを取り除いてください。",
                _ => $"シーン {nodeIds} に未知の異常({error.Kind})があります。",
            };
        }

        #endregion
    }
}
