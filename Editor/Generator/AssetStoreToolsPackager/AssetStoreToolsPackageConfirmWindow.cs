using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     パッケージへ含まれるアセットを階層表示し、出力の実行を確認するEditorWindow。
    /// </summary>
    internal sealed class AssetStoreToolsPackageConfirmWindow : EditorWindow
    {
        #region 外部向けAPI

        /// <summary>
        ///     出力計画の内容を表示する確認ウィンドウを開く。
        /// </summary>
        /// <param name="plan"> 提示する出力計画。 </param>
        /// <param name="onConfirmed"> 出力が承認されたときに呼ぶ処理。 </param>
        internal static void Open(AssetStoreToolsPackagePlan plan, Action onConfirmed)
        {
            // 表示内容を組み立てられない場合はウィンドウを生成しない。
            if (plan == null) { return; }

            // 実行時の計画をウィンドウへ固定し、承認後も同じ内容を出力する。
            AssetStoreToolsPackageConfirmWindow window = CreateInstance<AssetStoreToolsPackageConfirmWindow>();
            window.titleContent = new GUIContent("Export Confirmation");
            window.minSize = new Vector2(420f, 320f);
            window.Initialize(plan, onConfirmed);
            window.ShowUtility();
        }

        /// <summary>
        ///     提示する計画と承認時の処理を設定する。
        /// </summary>
        /// <remarks> 表示せずにUIを構築できるよう、Openから分けてテストから呼べるようにしている。 </remarks>
        /// <param name="plan"> 提示する出力計画。 </param>
        /// <param name="onConfirmed"> 出力が承認されたときに呼ぶ処理。 </param>
        internal void Initialize(AssetStoreToolsPackagePlan plan, Action onConfirmed)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            _onConfirmed = onConfirmed;
            _roots = BuildRoots(plan);
        }

        #endregion

        #region 内部処理

        /// <summary> 出力ボタンの要素名。テストから参照する。 </summary>
        internal const string EXPORT_BUTTON_NAME = "confirm-export";

        /// <summary> アセットツリーの要素名。テストから参照する。 </summary>
        internal const string TREE_NAME = "confirm-tree";

        /// <summary> ツリーが縮んでも確保する高さ。 </summary>
        private const float TREE_MIN_HEIGHT = 80f;

        private AssetStoreToolsPackagePlan _plan;
        private Action _onConfirmed;
        private List<AssetPathTreeNode> _roots;
        private bool _isConfirmed;

        /// <summary>
        ///     ウィンドウのUIを構築する。
        /// </summary>
        private void CreateGUI()
        {
            // ドメインリロードで計画を失った場合は提示できないため閉じる。
            if (_plan == null || _roots == null)
            {
                // CreateGUIの途中で閉じるとUIの構築が崩れるため、次のフレームで閉じる。
                EditorApplication.delayCall += CloseWithoutPlan;
                return;
            }

            BuildGUI();
        }

        /// <summary>
        ///     計画を失ったウィンドウを閉じる。
        /// </summary>
        private void CloseWithoutPlan()
        {
            EditorApplication.delayCall -= CloseWithoutPlan;
            if (this != null) { Close(); }
        }

        /// <summary>
        ///     出力内容の要約、階層ツリー、確定操作を構築する。
        /// </summary>
        /// <remarks> 表示前のインスタンスでも構築できるよう、CreateGUIから分けてテストから呼べるようにしている。 </remarks>
        internal void BuildGUI()
        {
            VisualElement root = rootVisualElement;
            root.Clear();
            SymphonyTheme.Apply(root);

            root.Add(SymphonyTheme.CreateHeader("以下のアセットを出力します", string.Empty));

            VisualElement summary = SymphonyTheme.CreateCard("Summary");
            summary.Add(CreateReadOnlyField("Pipeline", _plan.PipelineName));
            summary.Add(CreateReadOnlyField("Steps", BuildStepsLabel(_plan)));
            summary.Add(CreateReadOnlyField("Total Assets", _plan.TotalAssetCount.ToString()));
            root.Add(summary);

            // 計画のディレクトリ順を維持したまま、各ツリーを並べる。
            ScrollView tree = new(ScrollViewMode.Vertical)
            {
                name = TREE_NAME,
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
            };
            tree.AddToClassList("symphony-list");
            tree.style.flexGrow = 1;
            tree.style.flexShrink = 1;
            tree.style.minHeight = TREE_MIN_HEIGHT;
            foreach (AssetPathTreeNode node in _roots) { tree.Add(CreateNode(node)); }

            root.Add(tree);

            // Exportは承認状態を残して閉じ、Cancelは出力せず閉じる。
            Button exportButton = SymphonyTheme.CreateButton("Export", () =>
            {
                _isConfirmed = true;
                Close();
            }, true);
            exportButton.name = EXPORT_BUTTON_NAME;
            Button cancelButton = SymphonyTheme.CreateButton("Cancel", Close);
            root.Add(SettingsPageUtility.CreateButtonRow(exportButton, cancelButton));
        }

        /// <summary>
        ///     要約の1行を作る。長い値は欄の幅で折り返す。
        /// </summary>
        private static VisualElement CreateReadOnlyField(string label, string value)
        {
            VisualElement row = new();
            row.AddToClassList("symphony-summary-row");

            Label key = new(label);
            key.AddToClassList("symphony-summary-row__label");
            row.Add(key);

            // 手順の並びは長くなりやすいため、入力欄ではなく折り返すラベルで見せる。
            Label text = new(value);
            text.AddToClassList("symphony-summary-row__value");
            row.Add(text);
            return row;
        }

        /// <summary>
        ///     承認された場合にだけ出力処理を呼ぶ。
        /// </summary>
        private void OnDestroy()
        {
            // キャンセルやドメインリロードによる破棄では、出力を開始しない。
            if (_isConfirmed) { _onConfirmed?.Invoke(); }
        }

        /// <summary>
        ///     実行する手順を並び順のまま1行へ組み立てる。
        /// </summary>
        /// <remarks>
        ///     並べ替えは行わない。誤った順序をそのまま見せることが、順序の誤りに気づく手段になる。
        /// </remarks>
        /// <param name="plan"> 提示する出力計画。 </param>
        /// <returns> 矢印区切りの手順名。手順が無い場合はその旨を示す文字列。 </returns>
        private static string BuildStepsLabel(AssetStoreToolsPackagePlan plan)
        {
            // 手順が空でも確認画面を成立させ、設定不足を利用者へ明示する。
            if (plan.Steps.Count == 0) { return "（手順が設定されていません）"; }

            return string.Join(" → ", plan.Steps.Select(step => step.DisplayName));
        }

        /// <summary>
        ///     計画のディレクトリごとにツリーのルートを組み立てる。
        /// </summary>
        private static List<AssetPathTreeNode> BuildRoots(AssetStoreToolsPackagePlan plan)
        {
            return plan.Entries
                .Select(entry => AssetPathTreeNode.Build(
                    entry.AssetPaths.Select(path => ToRelativePath(path, entry.DirectoryPath)),
                    entry.Name))
                .ToList();
        }

        /// <summary>
        ///     ディレクトリからの相対パスへ変換する。
        /// </summary>
        /// <returns> ディレクトリ配下の場合は相対パス、それ以外は元のパス。 </returns>
        private static string ToRelativePath(string path, string directoryPath)
        {
            // 基準が無い場合や対象外のパスは、誤った文字数で切り詰めずそのまま表示する。
            if (string.IsNullOrEmpty(directoryPath)
                || !path.StartsWith(directoryPath, StringComparison.OrdinalIgnoreCase))
            {
                return path;
            }

            return path.Substring(directoryPath.Length).TrimStart('/');
        }

        /// <summary>
        ///     ノードとその子孫を折りたたみ付きで作る。
        /// </summary>
        private static VisualElement CreateNode(AssetPathTreeNode node)
        {
            // 子を持たないノードは折りたたみを出さず、アセット名として表示する。
            if (node.IsLeaf)
            {
                // アセットが1件も無いディレクトリは、出力時に警告になることを示す。
                string label = node.AssetCount == 0
                    ? $"{node.Name}（対象アセットなし）"
                    : node.Name;

                Label leaf = new(label);
                leaf.AddToClassList("symphony-tree__label");
                return leaf;
            }

            // 展開状態はノードが保持する。
            Foldout foldout = new() { text = $"{node.Name} ({node.AssetCount})", value = node.IsExpanded };
            foldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.target == foldout) { node.IsExpanded = evt.newValue; }
            });

            foreach (AssetPathTreeNode child in node.Children) { foldout.Add(CreateNode(child)); }

            return foldout;
        }

        #endregion
    }
}
