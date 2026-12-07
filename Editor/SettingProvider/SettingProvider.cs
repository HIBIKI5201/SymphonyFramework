using System.Collections.Generic;

using SymphonyFramework.Config;
using SymphonyFramework.Core;
using SymphonyFramework.Debugger;

using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;
using UnityEngine.UIElements;


using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Symphony FrameworkのルートProject Settings画面を提供する。
    /// </summary>
    // 6.x の名前（SymphonyFrameWork.Editor.SettingProvider）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Editor.SettingProvider",
        sourceAssembly: "SymphonyFrameWork.Editor",
        sourceClassName: "SymphonySettingProvider")]
    public sealed class SettingProvider
    {
        #region 外部向けAPI

        /// <summary> Project Settingsに表示するルート設定項目名。 </summary>
        public const string LABEL = Constant.SYMPHONY_FRAMEWORK;

        /// <summary> ルートSettingsProviderの完全な設定パス。 </summary>
        public const string SELF_PATH = EditorConstant.PROJECT_SETTING_PATH + LABEL;

        /// <summary> 子SettingsProviderが使用する設定パスの接頭辞。 </summary>
        public const string PROVIDER_PATH = EditorConstant.PROJECT_SETTING_PATH + LABEL + "/";

        /// <summary>
        ///     Framework設定用のSettingsProviderを生成する。
        /// </summary>
        [SettingsProvider]
        public static SettingsProvider CreateCustomSettingsProvider()
        {
            // Project単位の入口へ、個人設定とRuntime設定を編集するUI Toolkitの画面を登録する。
            SettingsProvider provider = new(SELF_PATH, SettingsScope.Project)
            {
                label = LABEL,
                activateHandler = (_, root) => BuildPage(root),
                deactivateHandler = ReleaseDebugHUDSerializedObject,
                keywords = new HashSet<string>(new[]
                {
                    "symphony",
                    "framework",
                    "asset",
                    "protection",
                    "service locator",
                    "log",
                    "debug",
                    "hud",
                    "shortcut",
                    "input action",
                    "setup",
                    "feature",
                }),
            };

            return provider;
        }

        #endregion

        #region 内部処理

        /// <summary> 機能一覧の要素名。テストから参照する。 </summary>
        internal const string FEATURE_SUMMARY_NAME = "feature-summary";

        private static DebugHUDConfig _serializedDebugHUDConfig;
        private static SerializedObject _debugHUDSerializedObject;

        /// <summary>
        ///     Frameworkの機能選択、アセット保護、ログ、Debug HUD Shortcut設定のページを構築する。
        /// </summary>
        /// <param name="root"> SettingsProviderから渡されるルート要素。 </param>
        internal static void BuildPage(VisualElement root)
        {
            VisualElement page = SettingsPageUtility.CreatePage(root, LABEL, DocumentPageEnum.EditorTools);
            page.Add(CreateFeatureSection());
            page.Add(CreateAssetProtectionSection());
            page.Add(CreatePartituraLogSection());
            page.Add(CreateDebugHUDShortcutSection());
            page.Add(CreateAdministratorSection());
        }

        /// <summary> Administratorのパネル表示トグルの名前の接頭辞。テストから参照する。 </summary>
        internal const string ADMINISTRATOR_TOGGLE_PREFIX = "administrator-panel-toggle-";

        /// <summary>
        ///     Symphony Administratorに出すパネルを選ぶ節を作る。
        /// </summary>
        /// <remarks>
        ///     見え方は開発者の好みのため、UserSettings/ の個人設定へ保存する。
        ///     開いているAdministratorは保存の通知を受けて表示を切り替える。
        /// </remarks>
        private static VisualElement CreateAdministratorSection()
        {
            VisualElement card = SymphonyTheme.CreateCard("Administrator");
            card.Add(SymphonyTheme.CreateHelp(
                "Window > SymphonyFramework > Symphony Administrator に表示するパネルを選びます。"
                + "開発者ごとの設定です（UserSettings/ に保存され、版管理には含めません）。"));

            UserSettingConfig config = UserSettingConfig.instance;
            Dictionary<AdministratorPanelKindEnum, Toggle> toggles = new();

            foreach (AdministratorCategoryEnum category in AdministratorPanelCatalog.AllCategories)
            {
                IReadOnlyList<AdministratorPanelKindEnum> panels = AdministratorPanelCatalog.GetPanels(category);

                Label title = new(AdministratorPanelCatalog.GetDisplayName(category));
                title.AddToClassList("symphony-card__subtitle");
                card.Add(title);

                VisualElement list = new();
                list.AddToClassList("symphony-list");
                foreach (AdministratorPanelKindEnum kind in panels)
                {
                    Toggle toggle = new()
                    {
                        text = AdministratorPanelCatalog.GetDisplayName(kind),
                        value = config.IsAdministratorPanelVisible(kind),
                        name = ADMINISTRATOR_TOGGLE_PREFIX + kind,
                    };
                    toggle.AddToClassList("symphony-list__item");
                    toggle.RegisterValueChangedCallback(evt => config.SetAdministratorPanelVisible(kind, evt.newValue));
                    toggles[kind] = toggle;
                    list.Add(toggle);
                }

                card.Add(list);

                // カテゴリー単位の一括切り替え。トグルの表示だけを合わせ、保存は1回にまとめる。
                void SetAll(bool isVisible)
                {
                    config.SetAdministratorPanelsVisible(panels, isVisible);
                    foreach (AdministratorPanelKindEnum kind in panels) { toggles[kind].SetValueWithoutNotify(isVisible); }
                }

                card.Add(SettingsPageUtility.CreateButtonRow(
                    SymphonyTheme.CreateButton("すべて表示", () => SetAll(true)),
                    SymphonyTheme.CreateButton("すべて隠す", () => SetAll(false))));
            }

            card.Add(SettingsPageUtility.CreateButtonRow(
                SymphonyTheme.CreateButton("Administrator を開く", Administrator.ShowWindow, true)));
            return card;
        }

        /// <summary> 有効なモジュールの一覧と、セットアップウィンドウを開くボタンを作る。 </summary>
        private static VisualElement CreateFeatureSection()
        {
            VisualElement card = SymphonyTheme.CreateCard("Features");

            FeatureSelection selection =
                FeatureSelection.FromConfig(FeatureSetupInitializer.LoadConfig());
            List<string> enabledNames = new();
            for (int i = 0; i < FeatureSelection.AllKinds.Count; i++)
            {
                FeatureKindEnum kind = FeatureSelection.AllKinds[i];
                if (selection.IsEnabled(kind)) { enabledNames.Add(kind.ToString()); }
            }

            string summary = 0 < enabledNames.Count
                ? "有効なモジュール: " + string.Join(", ", enabledNames)
                : "有効なモジュールはありません。";
            Label summaryLabel = SymphonyTheme.CreateHelp(summary);
            summaryLabel.name = FEATURE_SUMMARY_NAME;
            card.Add(summaryLabel);

            card.Add(SettingsPageUtility.CreateButtonRow(
                SymphonyTheme.CreateButton("セットアップを開く", SetupWindow.ShowWindow, true)));
            return card;
        }

        /// <summary> 開発者ごとのアセット保護設定を作る。 </summary>
        private static VisualElement CreateAssetProtectionSection()
        {
            VisualElement card = SymphonyTheme.CreateCard("Asset Protection");
            UserSettingConfig config = EditorConfigProvider.GetConfig<UserSettingConfig>();

            // 個人ごとの保護設定をUserSettings/SymphonyFramework配下のアセットへ即時保存する。
            EnumField protectionField = new("Protection Mode", config.AssetProtectionMode);
            protectionField.AddToClassList("symphony-field");
            protectionField.RegisterValueChangedCallback(evt =>
            {
                AssetProtectionModeEnum mode = (AssetProtectionModeEnum)evt.newValue;
                if (mode != config.AssetProtectionMode) { config.AssetProtectionMode = mode; }
            });
            card.Add(protectionField);
            card.Add(SymphonyTheme.CreateHelp("開発者ごとの設定です（UserSettings/ に保存され、版管理には含めません）。"));
            return card;
        }

        /// <summary> Partituraの開発者ごとのログ設定を作る。 </summary>
        private static VisualElement CreatePartituraLogSection()
        {
            VisualElement card = SymphonyTheme.CreateCard("Partitura Logs");
            UserSettingConfig config = EditorConfigProvider.GetConfig<UserSettingConfig>();

            card.Add(CreateLogToggle("Register", config.IsPartituraRegisterLogEnabled,
                value => config.IsPartituraRegisterLogEnabled = value));
            card.Add(CreateLogToggle("Get", config.IsPartituraGetLogEnabled,
                value => config.IsPartituraGetLogEnabled = value));
            card.Add(CreateLogToggle("Unregister / Destroy", config.IsPartituraUnregisterLogEnabled,
                value => config.IsPartituraUnregisterLogEnabled = value));
            return card;
        }

        /// <summary>
        ///     ログ設定のトグルを作る。変更は個人設定へ保存し、現在のEditorセッションへ反映する。
        /// </summary>
        private static Toggle CreateLogToggle(string label, bool value, global::System.Action<bool> apply)
        {
            Toggle toggle = new(label) { value = value };
            toggle.AddToClassList("symphony-field");
            toggle.AddToClassList("symphony-toggle");
            toggle.RegisterValueChangedCallback(evt =>
            {
                apply(evt.newValue);
                PackageInitializer.ApplyPartituraLogOptions();
            });
            return toggle;
        }

        /// <summary> Debug HUDの表示切り替えInput Actionの設定を作る。 </summary>
        private static VisualElement CreateDebugHUDShortcutSection()
        {
            VisualElement card = SymphonyTheme.CreateCard("Debug HUD Shortcut");
            card.Add(SymphonyTheme.CreateHelp(
                "EditorとDevelopment BuildでDebug HUDの表示を切り替えるInput Actionです。"
                + " 複数プラットフォーム向けのBindingを追加できます。"));

            // 画面を開いただけでRuntime Configの生成を開始せず、取得できたものだけを描画する。
            DebugHUDConfig config = ConfigProvider.GetConfig<DebugHUDConfig>();
            if (config == null)
            {
                card.Add(CreateMissingDebugHUDConfig());
                return card;
            }

            SerializedObject serializedObject = GetDebugHUDSerializedObject(config);
            PropertyField actionField = new(serializedObject.FindProperty("_toggleAction"), "Toggle Action");
            actionField.AddToClassList("symphony-field");
            actionField.Bind(serializedObject);
            card.Add(actionField);

            // Input SystemのPropertyDrawerは一部の操作を内部でApplyするため、シリアライズ結果の変化で保存を判断する。
            // 展開や選択だけでは保存せず、Actionの内容が変わった場合だけ再構築する。
            global::System.Action resetSnapshot = null;
            resetSnapshot = SettingsPageUtility.WatchSerializedChanges(card, config, () =>
            {
                config.RebuildToggleActionSerializationState();
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
                serializedObject.UpdateIfRequiredOrScript();
                resetSnapshot?.Invoke();
            });
            return card;
        }

        /// <summary> DebugHUDConfigが未生成の場合に、生成を要求する導線を作る。 </summary>
        private static VisualElement CreateMissingDebugHUDConfig()
        {
            VisualElement container = new();
            container.Add(SymphonyTheme.CreateHelp(
                "DebugHUDConfig がまだ生成されていません。通常はEditor起動時に生成されます。",
                true));
            container.Add(SettingsPageUtility.CreateButtonRow(
                SymphonyTheme.CreateButton("設定アセットを生成", RequestConfigGeneration)));
            return container;
        }

        /// <summary> 設定アセットの生成をOrchestratorへ要求する。 </summary>
        private static void RequestConfigGeneration()
        {
            if (!EditorOrchestrator.RequestPackageSetup())
            {
                Logger.LogDirect(
                    "Symphony Frameworkの初期化中のため、DebugHUDConfigの生成を要求できませんでした。",
                    LogKindEnum.Warning);
            }
        }

        /// <summary> 指定Configを対象とするDebug HUD設定用SerializedObjectを取得する。 </summary>
        /// <param name="config"> 編集対象のDebug HUD設定。 </param>
        /// <returns> 同じConfigの表示中は再利用するSerializedObject。 </returns>
        internal static SerializedObject GetDebugHUDSerializedObject(DebugHUDConfig config)
        {
            if (config == null) { throw new global::System.ArgumentNullException(nameof(config)); }

            if (_debugHUDSerializedObject != null && _serializedDebugHUDConfig == config)
            {
                return _debugHUDSerializedObject;
            }

            ReleaseDebugHUDSerializedObject();
            _serializedDebugHUDConfig = config;
            _debugHUDSerializedObject = new SerializedObject(config);
            return _debugHUDSerializedObject;
        }

        /// <summary> Debug HUD設定用SerializedObjectを解放する。 </summary>
        internal static void ReleaseDebugHUDSerializedObject()
        {
            _debugHUDSerializedObject?.Dispose();
            _debugHUDSerializedObject = null;
            _serializedDebugHUDConfig = null;
        }

        #endregion
    }
}
