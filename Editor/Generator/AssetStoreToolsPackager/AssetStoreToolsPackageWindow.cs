using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;

using SymphonyFramework.Core;
using SymphonyFramework.Debugger;

using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using static SymphonyFramework.Editor.AssetStoreToolsPackager;
using UnityEngine.Scripting.APIUpdating;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Asset Store Toolsの出力対象とパッケージ形式を選択するEditorWindow。
    /// </summary>
    // 6.x の名前（SymphonyFrameWork.Editor）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Editor",
        sourceAssembly: "SymphonyFrameWork.Editor")]
    public sealed class AssetStoreToolsPackageWindow : EditorWindow
    {
        #region 外部向けAPI

        /// <summary>
        ///     設定済みパスを検証してPackagerウィンドウを表示する。
        /// </summary>
        public static void ShowWindow()
        {
            string assetStoreToolsPath = AssetStoreToolsPackagerData.AssetStoreToolsPath;

            // 対象パスが未設定なら、操作不能なウィンドウを開かず設定不足を通知する。
            if (string.IsNullOrEmpty(assetStoreToolsPath))
            {
                Logger.LogDirect("AssetStoreToolsフォルダのパスが設定されていません。", LogKindEnum.Error);
                return;
            }

            // 設定済みでもUnityが認識できないフォルダなら、出力処理へ進ませない。
            if (!AssetDatabase.IsValidFolder(assetStoreToolsPath))
            {
                Logger.LogDirect($"AssetStoreToolsフォルダが存在しません: {assetStoreToolsPath}", LogKindEnum.Error);
                return;
            }
            // 同じ種類のウィンドウを再利用し、複数画面から設定状態が分岐することを防ぐ。
            AssetStoreToolsPackageWindow window = GetWindow<AssetStoreToolsPackageWindow>(false, WINDOW_TITLE, true);
            window.minSize = new Vector2(MIN_WIDTH, MIN_HEIGHT);
        }

        #endregion

        #region 内部処理

        /// <summary> タブのボタンへ付ける要素名の接頭辞。テストから参照する。 </summary>
        internal const string TAB_BUTTON_PREFIX = "packager-tab-";

        /// <summary> 出力対象ディレクトリの一覧の要素名。テストから参照する。 </summary>
        internal const string DIRECTORY_LIST_NAME = "packager-directories";

        /// <summary> 出力ボタンの要素名。テストから参照する。 </summary>
        internal const string EXPORT_BUTTON_NAME = "packager-export";

        /// <summary> 直前の出力先を開くボタンの要素名。テストから参照する。 </summary>
        internal const string REVEAL_BUTTON_NAME = "packager-reveal-export";

        /// <summary> インポート候補の一覧の要素名。テストから参照する。 </summary>
        internal const string IMPORT_LIST_NAME = "packager-import-candidates";

        private const string WINDOW_TITLE = "Asset Store Tools Packager";
        private const float MIN_WIDTH = 420f;
        private const float MIN_HEIGHT = 360f;
        private const string TAB_SELECTED_CLASS = "symphony-tab--selected";

        private readonly List<DirectoryItem> _directoryItems = new();
        private readonly List<AssetStoreToolsPackagePipeline> _pipelines = new();
        private int _selectedPipelineIndex;
        private string _lastExportPath = string.Empty;

        private PackagerTabEnum _tab = PackagerTabEnum.Export;
        private string _importDirectoryPath = string.Empty;
        private readonly List<AssetStoreToolsImportCandidate> _importCandidates = new();
        private bool _hasManifest;

        private VisualElement _content;
        private readonly Dictionary<PackagerTabEnum, Button> _tabButtons = new();

        /// <summary>
        ///     ウィンドウ有効化時に出力対象ディレクトリとパイプラインを読み込む。
        /// </summary>
        private void OnEnable()
        {
            // 表示前にProject Settingsと対象フォルダの現在値を反映する。
            RefreshDirectories();
            RefreshPipelines();

            // Windowの有効期間だけ購読し、無効化後に破棄済みUIを更新しない。
            AssetDatabase.importPackageCompleted += OnImportPackageCompleted;
        }

        /// <summary>
        ///     ウィンドウ無効化時に取り込み完了の購読を解除する。
        /// </summary>
        private void OnDisable()
        {
            AssetDatabase.importPackageCompleted -= OnImportPackageCompleted;
        }

        /// <summary>
        ///     パッケージの取り込みが完了したら、候補を読み直す。
        /// </summary>
        /// <remarks>
        ///     <c>AssetDatabase.ImportPackage</c> は <c>interactive: false</c> でも
        ///     取り込みの反映が非同期で、呼び出し直後は同梱の<c>ExportedVersion.json</c>が
        ///     まだ更新されていない。そのまま読むと、取り込んだはずのパッケージが
        ///     <c>Updated</c> のまま残る。
        /// </remarks>
        /// <param name="packageName"> 取り込みが完了したパッケージ名。 </param>
        private void OnImportPackageCompleted(string packageName)
        {
            // Export表示中はインポート候補を表示しないため、不要な再読込を避ける。
            if (_tab != PackagerTabEnum.Import) { return; }

            RefreshImportCandidates();
            RebuildContent();
        }

        /// <summary>
        ///     ウィンドウのUIを構築する。
        /// </summary>
        private void CreateGUI()
        {
            BuildGUI();
        }

        /// <summary>
        ///     rootVisualElementへ見出し、タブ、選択中のタブの内容を構築する。
        /// </summary>
        /// <remarks> 表示前のインスタンスでも構築できるよう、CreateGUIから分けてテストから呼べるようにしている。 </remarks>
        internal void BuildGUI()
        {
            VisualElement root = rootVisualElement;
            root.Clear();
            _tabButtons.Clear();
            SymphonyTheme.Apply(root);

            ScrollView scrollView = new(ScrollViewMode.Vertical)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
            };
            scrollView.style.flexGrow = 1;
            root.Add(scrollView);

            scrollView.Add(SymphonyTheme.CreateHeader(WINDOW_TITLE));

            VisualElement tabs = new();
            tabs.AddToClassList("symphony-tabs");
            foreach (PackagerTabEnum tab in (PackagerTabEnum[])Enum.GetValues(typeof(PackagerTabEnum)))
            {
                Button tabButton = new(() => SelectTab(tab)) { text = tab.ToString(), name = TAB_BUTTON_PREFIX + tab };
                tabButton.AddToClassList("symphony-tab");
                _tabButtons[tab] = tabButton;
                tabs.Add(tabButton);
            }

            scrollView.Add(tabs);

            _content = new VisualElement();
            scrollView.Add(_content);
            RebuildContent();
        }

        /// <summary>
        ///     タブを切り替え、入った時点で最新の状態を読み込む。
        /// </summary>
        /// <remarks>
        ///     Importは別プロジェクトで出力した直後に開くことがあり、
        ///     ExportはProject Settingsのパイプライン配列がウィンドウを開いたまま変わり得るため。
        /// </remarks>
        /// <param name="tab"> 表示するタブ。 </param>
        private void SelectTab(PackagerTabEnum tab)
        {
            if (_tab == tab) { return; }

            _tab = tab;
            switch (_tab)
            {
                case PackagerTabEnum.Export:
                    RefreshPipelines();
                    break;
                case PackagerTabEnum.Import:
                    RefreshImportCandidates();
                    break;
            }

            RebuildContent();
        }

        /// <summary>
        ///     選択中のタブの内容を作り直す。
        /// </summary>
        private void RebuildContent()
        {
            // 構築前に購読から呼ばれた場合は、次のCreateGUIで反映する。
            if (_content == null) { return; }

            foreach (KeyValuePair<PackagerTabEnum, Button> pair in _tabButtons)
            {
                pair.Value.EnableInClassList(TAB_SELECTED_CLASS, pair.Key == _tab);
            }

            _content.Clear();
            switch (_tab)
            {
                case PackagerTabEnum.Export:
                    BuildExportTab(_content);
                    break;
                case PackagerTabEnum.Import:
                    BuildImportTab(_content);
                    break;
            }
        }

        /// <summary>
        ///     ディレクトリ選択、出力形式、エクスポート操作を作る。
        /// </summary>
        /// <param name="parent"> 追加先。 </param>
        private void BuildExportTab(VisualElement parent)
        {
            VisualElement directoryCard = SymphonyTheme.CreateCard("Directories");
            parent.Add(directoryCard);

            Button exportButton = SymphonyTheme.CreateButton("Export Selected Directories", OnExportClicked, true);
            exportButton.name = EXPORT_BUTTON_NAME;

            // 出力対象が1件も選ばれていない間は、空の計画を作らせない。
            void RefreshExportButton() => exportButton.SetEnabled(_directoryItems.Any(d => d.IsSelected));

            // 明示的な更新操作では、対象ディレクトリとパイプラインを同時に読み直す。
            Button refreshButton = SymphonyTheme.CreateButton("Refresh", () =>
            {
                RefreshDirectories();
                RefreshPipelines();
                RebuildContent();
            });

            // 除外対象を再選択しない範囲で、一括操作を提供する。
            Button selectAllButton = SymphonyTheme.CreateButton("Select All", () =>
            {
                _directoryItems.Where(d => !d.IsIgnored).ToList().ForEach(d => d.IsSelected = true);
                RebuildContent();
            });
            Button deselectAllButton = SymphonyTheme.CreateButton("Deselect All", () =>
            {
                _directoryItems.ForEach(d => d.IsSelected = false);
                RebuildContent();
            });
            directoryCard.Add(SettingsPageUtility.CreateButtonRow(refreshButton, selectAllButton, deselectAllButton));

            // 除外対象は設定を示したまま、個別選択だけを無効化する。
            VisualElement list = new() { name = DIRECTORY_LIST_NAME };
            list.AddToClassList("symphony-list");
            foreach (DirectoryItem item in _directoryItems)
            {
                // チェックを左に置くため、ラベルではなく text へ名前を入れる。
                Toggle toggle = new()
                {
                    text = item.IsIgnored ? $"{item.Name} (Ignored)" : item.Name,
                    value = item.IsSelected,
                };
                toggle.AddToClassList("symphony-list__item");
                toggle.SetEnabled(!item.IsIgnored);
                toggle.RegisterValueChangedCallback(evt =>
                {
                    item.IsSelected = evt.newValue;
                    RefreshExportButton();
                });
                list.Add(toggle);
            }

            if (_directoryItems.Count == 0)
            {
                list.Add(SymphonyTheme.CreateHelp("出力対象のディレクトリが見つかりません。"));
            }

            directoryCard.Add(list);

            VisualElement exportCard = SymphonyTheme.CreateCard("Export");
            parent.Add(exportCard);

            // 実行可能なパイプラインが無ければ、設定案内を表示して出力を停止する。
            if (_pipelines.Count == 0)
            {
                exportCard.Add(SymphonyTheme.CreateHelp(
                    "出力パイプラインがアサインされていません。\n"
                    + "Project Settings > SymphonyFramework > Asset Store Tools Packager で"
                    + "アサインしてください。"));

                // 設定不足をその場で解消できるよう、該当するProject Settingsへ案内する。
                exportCard.Add(SettingsPageUtility.CreateButtonRow(SymphonyTheme.CreateButton(
                    "Open Project Settings",
                    () => SettingsService.OpenProjectSettings(AssetStoreToolsPackagerProvider.SELF_PATH))));
                return;
            }

            // 選択肢の表示名はアセット名。手順の内容は確認ウィンドウで提示する。
            List<string> labels = _pipelines.Select(pipeline => pipeline.name).ToList();
            PopupField<string> pipelineField = new("Export Pipeline", labels, _selectedPipelineIndex);
            pipelineField.AddToClassList("symphony-field");
            pipelineField.RegisterValueChangedCallback(_ => _selectedPipelineIndex = pipelineField.index);
            exportCard.Add(pipelineField);

            exportCard.Add(SettingsPageUtility.CreateButtonRow(exportButton));
            RefreshExportButton();

            // 出力した後だけ、出力先をOSのファイルブラウザーで開けるようにする。
            if (Directory.Exists(_lastExportPath))
            {
                Button revealButton = SymphonyTheme.CreateButton("Open Export Folder", RevealLastExport);
                revealButton.name = REVEAL_BUTTON_NAME;
                revealButton.tooltip = _lastExportPath;
                exportCard.Add(SettingsPageUtility.CreateButtonRow(revealButton));
            }
        }

        /// <summary>
        ///     承認された計画を出力し、出力先を画面から開けるようにする。
        /// </summary>
        /// <param name="plan"> 出力する計画。 </param>
        private void ExportPlan(AssetStoreToolsPackagePlan plan)
        {
            AssetStoreToolsPackageExportContext context = Export(plan);
            if (context != null) { SetLastExportPath(context.ExportFullPath); }
        }

        /// <summary>
        ///     選択できるパイプラインを、Project Settingsを読まずに差し替える。
        /// </summary>
        /// <remarks> 利用者の設定を書き換えずに画面を検証するため、テストから使う。 </remarks>
        /// <param name="pipelines"> 表示するパイプライン。 </param>
        internal void SetPipelines(IEnumerable<AssetStoreToolsPackagePipeline> pipelines)
        {
            _pipelines.Clear();
            _pipelines.AddRange(pipelines);
            _selectedPipelineIndex = 0;
            RebuildContent();
        }

        /// <summary>
        ///     直前の出力先を記録し、画面へ反映する。
        /// </summary>
        /// <param name="exportPath"> 出力先フォルダの絶対パス。 </param>
        internal void SetLastExportPath(string exportPath)
        {
            _lastExportPath = Path.GetFullPath(exportPath);

            // 確認ウィンドウの承認より先に、このウィンドウが閉じられている場合がある。
            if (this != null && _content != null) { RebuildContent(); }
        }

        /// <summary>
        ///     直前の出力先を、OSのファイルブラウザーで表示する。
        /// </summary>
        private void RevealLastExport()
        {
            // 出力後に手で削除された場合は、開けないボタンを残さない。
            if (!Directory.Exists(_lastExportPath))
            {
                Logger.LogDirect($"出力先が見つかりません: {_lastExportPath}", LogKindEnum.Warning);
                RebuildContent();
                return;
            }

            EditorUtility.RevealInFinder(_lastExportPath);
        }

        /// <summary>
        ///     選択中のディレクトリから出力計画を作り、確認ウィンドウを開く。
        /// </summary>
        private void OnExportClicked()
        {
            string[] selectedDirs = _directoryItems
                .Where(d => d.IsSelected)
                .Select(d => d.Path)
                .ToArray();

            // 出力対象が無い場合とパイプラインが外れた場合は、空の計画を作らない。
            if (selectedDirs.Length == 0 || _selectedPipelineIndex >= _pipelines.Count) { return; }

            // 出力内容を確定してから提示し、確認ウィンドウの承認を受けて実行する。
            AssetStoreToolsPackagePlan plan = CreatePlan(selectedDirs, _pipelines[_selectedPipelineIndex]);

            // 有効な計画だけを確認画面へ渡し、承認された同一インスタンスを出力する。
            if (plan != null) { AssetStoreToolsPackageConfirmWindow.Open(plan, () => ExportPlan(plan)); }
        }

        /// <summary>
        ///     出力済みフォルダの選択と、差分インポートの操作を作る。
        /// </summary>
        /// <param name="parent"> 追加先。 </param>
        private void BuildImportTab(VisualElement parent)
        {
            VisualElement sourceCard = SymphonyTheme.CreateCard("Import Source");
            parent.Add(sourceCard);

            TextField pathField = new("Import Directory") { value = _importDirectoryPath, isReadOnly = true };
            pathField.AddToClassList("symphony-field");
            sourceCard.Add(pathField);

            // 出力先設定の外にある受け取り済みフォルダも、OSの選択画面から直接指定できるようにする。
            Button selectButton = SymphonyTheme.CreateButton("Select Folder", SelectImportDirectory);

            // 選択中のディレクトリから、マニフェストと現在のリビジョンを読み直す。
            Button refreshButton = SymphonyTheme.CreateButton("Refresh", () =>
            {
                RefreshImportCandidates();
                RebuildContent();
            });
            refreshButton.SetEnabled(!string.IsNullOrEmpty(_importDirectoryPath));
            sourceCard.Add(SettingsPageUtility.CreateButtonRow(selectButton, refreshButton));

            // 取り込み元が未指定なら、候補一覧を作らず選択方法を案内する。
            if (string.IsNullOrEmpty(_importDirectoryPath))
            {
                sourceCard.Add(SymphonyTheme.CreateHelp(
                    "取り込み元のディレクトリが選択されていません。\n"
                    + "Select Folder から PackageManifest.json を含む出力済みディレクトリを選択してください。"));
                return;
            }

            // 統合パッケージだけの出力は差分単位を持たないため、インポート操作を表示しない。
            if (!_hasManifest)
            {
                sourceCard.Add(SymphonyTheme.CreateHelp(
                    $"{EditorConstant.ASSET_STORE_TOOLS_MANIFEST_FILE_NAME} がありません。\n"
                    + "統合パッケージだけで出力した場合、差分インポートの対象になりません。",
                    true));
                return;
            }

            parent.Add(CreateImportCandidatesCard());
        }

        /// <summary>
        ///     OSのフォルダ選択画面から取り込み元を選ぶ。
        /// </summary>
        private void SelectImportDirectory()
        {
            string initialDirectory = Directory.Exists(_importDirectoryPath)
                ? _importDirectoryPath
                : AssetStoreToolsPackageImporter.GetExportRootPath();
            string selectedDirectory = EditorUtility.OpenFolderPanel(
                "Select Exported Package Directory", initialDirectory, string.Empty);

            // キャンセル時は現在の選択と候補を維持する。
            if (string.IsNullOrEmpty(selectedDirectory)) { return; }

            _importDirectoryPath = selectedDirectory.Replace('\\', '/');
            RefreshImportCandidates();
            RebuildContent();
        }

        /// <summary>
        ///     インポート候補の一覧と、一括選択・実行の操作を作る。
        /// </summary>
        private VisualElement CreateImportCandidatesCard()
        {
            VisualElement card = SymphonyTheme.CreateCard("Packages");

            Button importButton = SymphonyTheme.CreateButton(string.Empty, OnImportClicked, true);

            // 選択が空の間は、件数0のインポート要求を発生させない。
            void RefreshImportButton()
            {
                int selectedCount = _importCandidates.Count(candidate => candidate.IsSelected);
                importButton.text = $"Import Selected Packages ({selectedCount})";
                importButton.SetEnabled(selectedCount > 0);
            }

            // 更新が必要な項目だけの再選択と、全解除を一括操作として提供する。
            Button selectUpdatedButton = SymphonyTheme.CreateButton("Select Updated", () =>
            {
                _importCandidates.ForEach(candidate =>
                    candidate.IsSelected = AssetStoreToolsImportPlanner.IsSelectedByDefault(candidate.State));
                RebuildContent();
            });
            Button deselectAllButton = SymphonyTheme.CreateButton("Deselect All", () =>
            {
                _importCandidates.ForEach(candidate => candidate.IsSelected = false);
                RebuildContent();
            });
            card.Add(SettingsPageUtility.CreateButtonRow(selectUpdatedButton, deselectAllButton));

            // マニフェストの順序を維持して、候補ごとの選択状態を並べる。
            VisualElement list = new() { name = IMPORT_LIST_NAME };
            list.AddToClassList("symphony-list");
            foreach (AssetStoreToolsImportCandidate candidate in _importCandidates)
            {
                Toggle toggle = new() { text = BuildCandidateLabel(candidate), value = candidate.IsSelected };
                toggle.AddToClassList("symphony-list__item");
                toggle.RegisterValueChangedCallback(evt =>
                {
                    candidate.IsSelected = evt.newValue;
                    RefreshImportButton();
                });
                list.Add(toggle);
            }

            card.Add(list);
            card.Add(SettingsPageUtility.CreateButtonRow(importButton));
            RefreshImportButton();
            return card;
        }

        /// <summary>
        ///     選択中の候補を取り込む。
        /// </summary>
        private void OnImportClicked()
        {
            AssetStoreToolsPackageImporter.Import(_importDirectoryPath, _importCandidates);

            // ここでは選択状態を戻すだけ。リビジョンの反映は非同期なので、
            // 最終的な状態は importPackageCompleted の購読側で読み直す。
            RefreshImportCandidates();
            RebuildContent();
        }

        /// <summary>
        ///     候補1件分の表示名を組み立てる。
        /// </summary>
        /// <param name="candidate"> 表示するインポート候補。 </param>
        /// <returns> 名前、状態、リビジョンの変化を含む表示名。 </returns>
        private static string BuildCandidateLabel(AssetStoreToolsImportCandidate candidate)
        {
            string versionText = candidate.LocalVersion == null
                ? $"→ v{candidate.ManifestVersion}"
                : $"v{candidate.LocalVersion.Value} → v{candidate.ManifestVersion}";

            return $"{candidate.Name}  [{candidate.State}]  {versionText}";
        }

        /// <summary>
        ///     選択中の出力済みフォルダからインポート候補を読み直す。
        /// </summary>
        private void RefreshImportCandidates()
        {
            _importCandidates.Clear();
            _hasManifest = false;

            // 取り込み元が未指定なら、空の候補表示を維持する。
            if (string.IsNullOrEmpty(_importDirectoryPath)) { return; }

            _hasManifest = AssetStoreToolsVersionLogStore.LoadManifest(_importDirectoryPath) != null;
            _importCandidates.AddRange(
                AssetStoreToolsPackageImporter.BuildCandidates(_importDirectoryPath));
        }

        /// <summary>
        ///     Project Settingsからパイプラインの一覧を読み直す。
        /// </summary>
        /// <remarks>
        ///     参照が外れたままの要素は選択肢から除く。
        ///     Project Settingsの配列はnullを持てるため。
        /// </remarks>
        private void RefreshPipelines()
        {
            _pipelines.Clear();
            _pipelines.AddRange(
                AssetStoreToolsPackagerData.Pipelines.Where(pipeline => pipeline != null));

            // 削除されたパイプラインを指す選択位置は、利用可能な先頭へ戻す。
            if (_selectedPipelineIndex >= _pipelines.Count) { _selectedPipelineIndex = 0; }
        }

        /// <summary>
        ///     ディレクトリ一覧をリフレッシュして、AssetStoreToolsPackagerから情報を取得する。
        /// </summary>
        private void RefreshDirectories()
        {
            _directoryItems.Clear();

            // 設定の除外状態をUI項目へ写し、除外対象を既定選択から外す。
            IReadOnlyList<PackageDirectoryInfo> infos = GetPackageDirectories();
            foreach (PackageDirectoryInfo info in infos)
            {
                _directoryItems.Add(new DirectoryItem
                {
                    Path = info.Path,
                    Name = info.Name,
                    IsSelected = !info.IsIgnored,
                    IsIgnored = info.IsIgnored
                });
            }
        }

        /// <summary>
        ///     ウィンドウが持つタブを表す。
        /// </summary>
        private enum PackagerTabEnum
        {
            #region 外部向けAPI

            /// <summary> パッケージを出力する。 </summary>
            Export,

            /// <summary> 出力済みパッケージのうち更新されたものを取り込む。 </summary>
            Import,

            #endregion
        }

        /// <summary>
        ///     パッケージ候補ディレクトリ1件分の表示状態を保持する。
        /// </summary>
        private sealed class DirectoryItem
        {
            #region 外部向けAPI

            /// <summary> パッケージ対象ディレクトリのパス。 </summary>
            public string Path;

            /// <summary> UIへ表示するディレクトリ名。 </summary>
            public string Name;

            /// <summary> ユーザーが出力対象として選択しているかを示す。 </summary>
            public bool IsSelected;

            /// <summary> 除外設定により選択できないかを示す。 </summary>
            public bool IsIgnored;

            #endregion
        }

        #endregion
    }
}
