using System;
using System.Collections.Generic;
using System.Linq;

using SymphonyFramework.Config;
using SymphonyFramework.Core;
using SymphonyFramework.Debugger;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Scripting.APIUpdating;


using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     SymphonyFrameworkの管理パネルを表示する。
    /// </summary>
    // 6.x の名前（SymphonyFrameWork.Editor）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Editor",
        sourceAssembly: "SymphonyFrameWork.Editor",
        sourceClassName: "SymphonyAdministrator")]
    public sealed class Administrator : EditorWindow
    {
        #region 外部向けAPI

        /// <summary> 管理パネルを構成するUXMLファイルの基準パス。 </summary>
        // パッケージ導入とAssets直置きのどちらでも同じUXMLを解決できる基準パスを使用する。
        public static string UITK_UXML_PATH = EditorConstant.UITK_PATH + "UXML/";

        /// <summary>
        ///     管理パネルを表示する。
        /// </summary>
        [MenuItem(Constant.WINDOW_MENU_PATH + WINDOW_NAME, priority = 0)]
        public static void ShowWindow()
        {
            // 同じ種類のEditorWindowを再利用し、メニュー名とタイトルを一致させる。
            Administrator window = GetWindow<Administrator>();
            window.titleContent = new GUIContent(WINDOW_NAME);
        }

        #endregion

        #region 内部処理

        private const string WINDOW_NAME = "Symphony Administrator";

        private FermataWindow _pauseWindow;
        private PartituraWindow _partituraWindow;
        private AttaccaWindow _sceneLoaderWindow;
        private SuiteWindow _sceneBlockWindow;
        private AutoEnumGeneratorWindow _generatorWindow;
        private ManuscriptWindow _saveDataRegistryWindow;
        private DebugHUDWindow _debugHUDWindow;

        /// <summary> パネルを包む要素の名前の接頭辞。テストから参照する。 </summary>
        internal const string PANEL_HOST_PREFIX = "admin-panel-";

        /// <summary> カテゴリーのタブの名前の接頭辞。テストから参照する。 </summary>
        internal const string CATEGORY_TAB_PREFIX = "admin-category-";

        /// <summary> 無効なモジュールの代わりに出す1行の名前。テストから参照する。 </summary>
        internal const string DISABLED_NOTE_NAME = "admin-disabled-note";

        /// <summary> パネルに足す「設定を開く」ボタンの名前。 </summary>
        internal const string SETTINGS_BUTTON_NAME = "button-settings";

        private const string TAB_SELECTED_CLASS = "symphony-tab--selected";

        /// <summary> 選択中のカテゴリー。ドメインリロードを跨いで残す。 </summary>
        [SerializeField]
        private AdministratorCategoryEnum _category = AdministratorCategoryEnum.Runtime;

        private readonly Dictionary<AdministratorPanelKindEnum, PanelHost> _hosts = new();
        private readonly Dictionary<AdministratorCategoryEnum, Button> _categoryTabs = new();
        private string _featureSnapshot;

        /// <summary>
        ///     UXMLから管理パネルを構築する。
        /// </summary>
        private void OnEnable()
        {
            // UXMLをロードできた場合だけ、各パネルを取得してWindow側の購読解除対象として保持する。
            TemplateContainer container = LoadWindow();

            // 読み込み成功時は子パネルを保持し、失敗時は構築不能を診断できるよう通知する。
            if (container != null)
            {
                _pauseWindow = container.Q<FermataWindow>();
                _partituraWindow = container.Q<PartituraWindow>();
                _sceneLoaderWindow = container.Q<AttaccaWindow>();
                _sceneBlockWindow = container.Q<SuiteWindow>();
                _generatorWindow = container.Q<AutoEnumGeneratorWindow>();
                _saveDataRegistryWindow = container.Q<ManuscriptWindow>();
                _debugHUDWindow = container.Q<DebugHUDWindow>();
                BuildLayout(container);
            }
            else
            {
                Logger.LogDirect("ウィンドウがロードできませんでした", LogKindEnum.Warning);
            }

            UserSettingConfig.OnAdministratorPanelVisibilityChanged += ApplyVisibility;
        }

        /// <summary>
        ///     保持中の管理パネルリソースを解放する。
        /// </summary>
        /// <remarks>
        ///     各パネルは状態変更eventを購読しており、Editor更新ごとのpollingは行わない。
        /// </remarks>
        private void OnDisable()
        {
            UserSettingConfig.OnAdministratorPanelVisibilityChanged -= ApplyVisibility;

            // OnEnableで開始した長寿命な購読を対で解除し、Window破棄後のコールバックを防ぐ。
            _pauseWindow?.Dispose();
            _partituraWindow?.Dispose();
            _sceneLoaderWindow?.Dispose();
            _sceneBlockWindow?.Dispose();
            _saveDataRegistryWindow?.Dispose();
            _debugHUDWindow?.Dispose();
            _pauseWindow = null;
            _partituraWindow = null;
            _sceneLoaderWindow = null;
            _sceneBlockWindow = null;
            _saveDataRegistryWindow = null;
            _debugHUDWindow = null;
            _hosts.Clear();
            _categoryTabs.Clear();
        }

        /// <summary>
        ///     見出しとカテゴリーのタブを置き、全パネルを並び順に包み直す。
        /// </summary>
        /// <param name="container"> UXMLから生成したルート。 </param>
        private void BuildLayout(TemplateContainer container)
        {
            ScrollView scrollView = container.Q<ScrollView>();
            if (scrollView == null) { return; }

            container.style.flexGrow = 1;
            _hosts.Clear();
            _categoryTabs.Clear();

            Dictionary<AdministratorPanelKindEnum, VisualElement> panels = new()
            {
                { AdministratorPanelKindEnum.Fermata, _pauseWindow },
                { AdministratorPanelKindEnum.Partitura, _partituraWindow },
                { AdministratorPanelKindEnum.Attacca, _sceneLoaderWindow },
                { AdministratorPanelKindEnum.Suite, _sceneBlockWindow },
                { AdministratorPanelKindEnum.Manuscript, _saveDataRegistryWindow },
                { AdministratorPanelKindEnum.Sonority, new SonorityPanel() },
                { AdministratorPanelKindEnum.DebugHUD, _debugHUDWindow },
                { AdministratorPanelKindEnum.Features, new FeaturesPanel() },
                { AdministratorPanelKindEnum.AutoEnumGenerator, _generatorWindow },
                { AdministratorPanelKindEnum.BuildValidation, new BuildValidationPanel() },
                { AdministratorPanelKindEnum.AssetProtection, new AssetProtectionPanel() },
                { AdministratorPanelKindEnum.AssetStoreToolsPackager, new AssetStoreToolsPackagerPanel() },
                { AdministratorPanelKindEnum.Log, new LogPanel() },
            };

            scrollView.Clear();
            scrollView.Add(SymphonyTheme.CreateHeader(WINDOW_NAME));

            VisualElement tabs = new();
            tabs.AddToClassList("symphony-tabs");
            foreach (AdministratorCategoryEnum category in AdministratorPanelCatalog.AllCategories)
            {
                Button tab = new(() => SelectCategory(category))
                {
                    text = AdministratorPanelCatalog.GetDisplayName(category),
                    name = CATEGORY_TAB_PREFIX + category,
                };
                tab.AddToClassList("symphony-tab");
                _categoryTabs[category] = tab;
                tabs.Add(tab);
            }

            scrollView.Add(tabs);

            // 対応表の順に並べ直す。UXMLに無いパネルはここで作ったものを使う。
            foreach (AdministratorPanelKindEnum kind in AdministratorPanelCatalog.AllPanels)
            {
                if (!panels.TryGetValue(kind, out VisualElement panel) || panel == null) { continue; }

                PanelHost host = new(kind, panel, OpenSettings);
                _hosts[kind] = host;
                scrollView.Add(host.Root);
            }

            ApplyVisibility();

            // セットアップの変更を追い、無効になったモジュールのパネルを1行の案内へ切り替える。
            container.schedule.Execute(RefreshFeatureState).Every(AdministratorPanelUtility.REFRESH_INTERVAL_MS);
        }

        /// <summary>
        ///     表示するカテゴリーを切り替える。
        /// </summary>
        /// <param name="category"> 表示するカテゴリー。 </param>
        private void SelectCategory(AdministratorCategoryEnum category)
        {
            _category = category;
            ApplyVisibility();
        }

        /// <summary>
        ///     セットアップの選択が変わった場合だけ表示を更新する。
        /// </summary>
        private void RefreshFeatureState()
        {
            FeatureSelection selection = FeatureSelection.FromConfig(FeatureSetupInitializer.LoadConfig());
            string snapshot = string.Concat(FeatureSelection.AllKinds.Select(kind => selection.IsEnabled(kind) ? '1' : '0'));
            if (snapshot == _featureSnapshot) { return; }

            ApplyVisibility();
        }

        /// <summary>
        ///     カテゴリー、表示設定、セットアップの選択から各パネルの表示を決める。
        /// </summary>
        private void ApplyVisibility()
        {
            foreach (KeyValuePair<AdministratorCategoryEnum, Button> pair in _categoryTabs)
            {
                pair.Value.EnableInClassList(TAB_SELECTED_CLASS, pair.Key == _category);
            }

            FeatureSelection selection = FeatureSelection.FromConfig(FeatureSetupInitializer.LoadConfig());
            _featureSnapshot = string.Concat(FeatureSelection.AllKinds.Select(kind => selection.IsEnabled(kind) ? '1' : '0'));
            UserSettingConfig settings = UserSettingConfig.instance;

            foreach (PanelHost host in _hosts.Values)
            {
                bool isShown = AdministratorPanelCatalog.GetCategory(host.Kind) == _category
                    && settings.IsAdministratorPanelVisible(host.Kind);
                host.Apply(isShown, AdministratorPanelCatalog.IsAvailable(host.Kind, selection));
            }
        }

        /// <summary>
        ///     パネルに対応する設定の編集先を開く。
        /// </summary>
        /// <remarks>
        ///     環境設定に当たる値はAdministratorでは編集せず、Project Settingsか設定アセットへ移す。
        /// </remarks>
        /// <param name="kind"> 対象のパネル。 </param>
        private static void OpenSettings(AdministratorPanelKindEnum kind)
        {
            string path = AdministratorPanelCatalog.GetSettingsPath(kind);
            if (path != null)
            {
                SettingsService.OpenProjectSettings(path);
                return;
            }

            // Project Settingsに画面を持たない設定は、Resources配下の設定アセットを選択する。
            UnityEngine.Object asset = kind switch
            {
                AdministratorPanelKindEnum.Attacca or AdministratorPanelKindEnum.Suite =>
                    ConfigProvider.GetConfig<SceneLoadConfig>(),
                AdministratorPanelKindEnum.Sonority => ConfigProvider.GetConfig<AudioConfig>(),
                _ => null,
            };

            if (asset == null)
            {
                Logger.LogDirect(
                    $"{AdministratorPanelCatalog.GetDisplayName(kind)} の設定アセットが見つかりません。"
                    + " Project Settings > SymphonyFramework から生成してください。",
                    LogKindEnum.Warning);
                return;
            }

            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        /// <summary>
        ///     パネルが設定の編集先を持つかを返す。
        /// </summary>
        /// <param name="kind"> 対象のパネル。 </param>
        /// <returns> 持つ場合はtrue。 </returns>
        internal static bool HasSettings(AdministratorPanelKindEnum kind) =>
            AdministratorPanelCatalog.GetSettingsPath(kind) != null
            || kind is AdministratorPanelKindEnum.Attacca
                or AdministratorPanelKindEnum.Suite
                or AdministratorPanelKindEnum.Sonority;

        /// <summary>
        ///     1つのパネルと、無効時に代わりに出す案内を包む。
        /// </summary>
        private sealed class PanelHost
        {
            /// <summary>
            ///     パネルを包み、設定ボタンを差し込む準備をする。
            /// </summary>
            internal PanelHost(
                AdministratorPanelKindEnum kind,
                VisualElement panel,
                Action<AdministratorPanelKindEnum> openSettings)
            {
                Kind = kind;
                _panel = panel;
                _openSettings = openSettings;

                Root = new VisualElement { name = PANEL_HOST_PREFIX + kind };
                panel.RemoveFromHierarchy();
                Root.Add(panel);

                // 無効なモジュールのパネルは中身を出さず、1行だけで知らせる。
                _note = new VisualElement { name = DISABLED_NOTE_NAME };
                _note.AddToClassList("base");
                _note.AddToClassList("symphony-panel-note");
                _note.Add(new Label($"{AdministratorPanelCatalog.GetDisplayName(kind)}: 無効（Setup で有効化）"));
                _note.Add(SymphonyTheme.CreateButton("セットアップを開く", SetupWindow.ShowWindow));
                Root.Add(_note);

                // UXMLのパネルは非同期に中身を作るため、ドキュメントボタンが現れた時点で設定ボタンを並べる。
                if (HasSettings(kind))
                {
                    panel.RegisterCallback<GeometryChangedEvent>(TryInsertSettingsButton);
                    TryInsertSettingsButton(null);
                }
            }

            /// <summary> 対象のパネル。 </summary>
            internal AdministratorPanelKindEnum Kind { get; }

            /// <summary> 包んだ要素。 </summary>
            internal VisualElement Root { get; }

            /// <summary>
            ///     表示と、有効・無効の見せ方を切り替える。
            /// </summary>
            /// <param name="isShown"> 表示する場合はtrue。 </param>
            /// <param name="isAvailable"> 前提の機能が有効な場合はtrue。 </param>
            internal void Apply(bool isShown, bool isAvailable)
            {
                Root.style.display = isShown ? DisplayStyle.Flex : DisplayStyle.None;
                _panel.style.display = isAvailable ? DisplayStyle.Flex : DisplayStyle.None;
                _note.style.display = isAvailable ? DisplayStyle.None : DisplayStyle.Flex;
            }

            private readonly VisualElement _panel;
            private readonly VisualElement _note;
            private readonly Action<AdministratorPanelKindEnum> _openSettings;
            private bool _isSettingsInserted;

            /// <summary>
            ///     ドキュメントボタンの隣へ「設定を開く」を並べる。
            /// </summary>
            private void TryInsertSettingsButton(GeometryChangedEvent _)
            {
                if (_isSettingsInserted) { return; }

                Button documentButton = _panel.Q<Button>(DocumentationGUI.DOCUMENT_BUTTON_NAME);
                if (documentButton?.parent == null) { return; }

                _isSettingsInserted = true;
                _panel.UnregisterCallback<GeometryChangedEvent>(TryInsertSettingsButton);

                VisualElement parent = documentButton.parent;
                VisualElement actions = new();
                actions.AddToClassList("symphony-panel-actions");
                parent.Insert(parent.IndexOf(documentButton), actions);

                Button settingsButton = new(() => _openSettings(Kind))
                {
                    text = "設定を開く",
                    name = SETTINGS_BUTTON_NAME,
                };
                settingsButton.AddToClassList("document-button");
                actions.Add(settingsButton);
                actions.Add(documentButton);
            }
        }

        /// <summary>
        ///     管理パネルのUXMLを読み込む。
        /// </summary>
        /// <returns> インスタンス化した管理ウィンドウのルート要素。 </returns>
        private TemplateContainer LoadWindow()
        {
            // 再有効化時に古いVisualElementとその匿名ラムダ購読をルートから切り離す。
            rootVisualElement.Clear();

            // パッケージ導入とAssets直置きの双方を解決する共通基準パスからUXMLを取得する。
            VisualTreeAsset windowTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                EditorConstant.UITK_PATH + "SymphonyWindow.uxml");
            ;
            // UXMLが見つかった場合だけツリーを構築し、見つからなければ診断を残す。
            if (windowTree != null)
            {
                // 読み込んだツリーをWindowへ追加し、子パネル検索用のルートを返す。
                TemplateContainer windowElement = windowTree.Instantiate();
                rootVisualElement.Add(windowElement);
                return windowElement;
            }

            // UXMLが見つからない場合は、不完全なルートを返さず呼び出し側へ失敗を伝える。
            Logger.LogDirect("ウィンドウが見つかりません", LogKindEnum.Error);
            return null;
        }

        #endregion
    }
}
