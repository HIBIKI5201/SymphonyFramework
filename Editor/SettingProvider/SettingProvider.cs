using System.Collections.Generic;

using SymphonyFramework.Config;
using SymphonyFramework.Core;
using SymphonyFramework.Debugger;

using UnityEditor;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;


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
            // Project単位の入口へ、個人設定とRuntime設定を編集するIMGUI画面を登録する。
            SettingsProvider provider = new(SELF_PATH, SettingsScope.Project)
            {
                label = LABEL,
                guiHandler = IMGUI,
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

        private static DebugHUDConfig _serializedDebugHUDConfig;
        private static SerializedObject _debugHUDSerializedObject;

        /// <summary>
        ///     Frameworkのアセット保護、ログ、Debug HUD Shortcut設定を描画する。
        /// </summary>
        private static void IMGUI(string searchContext)
        {
            DocumentationGUI.DrawOpenButton(DocumentPageEnum.EditorTools);

            DrawFeatureSelection();

            UserSettingConfig config =
                EditorConfigProvider.GetConfig<UserSettingConfig>();

            // 個人ごとの保護設定をUserSettings/SymphonyFramework配下のアセットへ即時保存する。
            EditorGUILayout.LabelField("Asset Protection", EditorStyles.boldLabel);
            AssetProtectionModeEnum protectionMode =
                (AssetProtectionModeEnum)EditorGUILayout.EnumPopup(
                    "Protection Mode",
                    config.AssetProtectionMode);
            if (protectionMode != config.AssetProtectionMode) { config.AssetProtectionMode = protectionMode; }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Partitura Logs", EditorStyles.boldLabel);

            bool isSetInstanceLogEnabled = EditorGUILayout.Toggle(
                "Register",
                config.IsPartituraRegisterLogEnabled);
            bool isGetInstanceLogEnabled = EditorGUILayout.Toggle(
                "Get",
                config.IsPartituraGetLogEnabled);
            bool isDestroyInstanceLogEnabled = EditorGUILayout.Toggle(
                "Unregister / Destroy",
                config.IsPartituraUnregisterLogEnabled);

            bool hasLogOptionChanged =
                isSetInstanceLogEnabled != config.IsPartituraRegisterLogEnabled ||
                isGetInstanceLogEnabled != config.IsPartituraGetLogEnabled ||
                isDestroyInstanceLogEnabled != config.IsPartituraUnregisterLogEnabled;
            if (hasLogOptionChanged)
            {
                // 個人設定を保存した後、現在のEditorセッションで使うログオプションへ反映する。
                config.IsPartituraRegisterLogEnabled = isSetInstanceLogEnabled;
                config.IsPartituraGetLogEnabled = isGetInstanceLogEnabled;
                config.IsPartituraUnregisterLogEnabled = isDestroyInstanceLogEnabled;
                PackageInitializer.ApplyPartituraLogOptions();
            }

            EditorGUILayout.Space();
            DrawDebugHUDShortcut();
        }

        /// <summary> 有効なモジュールの一覧と、セットアップウィンドウを開くボタンを描画する。 </summary>
        private static void DrawFeatureSelection()
        {
            EditorGUILayout.LabelField("Features", EditorStyles.boldLabel);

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
            EditorGUILayout.HelpBox(summary, MessageType.None);

            if (GUILayout.Button("セットアップを開く")) { SetupWindow.ShowWindow(); }

            EditorGUILayout.Space();
        }

        /// <summary> Debug HUDの表示切り替えInput Actionを描画する。 </summary>
        private static void DrawDebugHUDShortcut()
        {
            EditorGUILayout.LabelField("Debug HUD Shortcut", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "EditorとDevelopment BuildでDebug HUDの表示を切り替えるInput Actionです。"
                + " 複数プラットフォーム向けのBindingを追加できます。",
                MessageType.Info);

            // 画面を開いただけでRuntime Configの生成を開始せず、取得できたものだけを描画する。
            DebugHUDConfig config = ConfigProvider.GetConfig<DebugHUDConfig>();
            if (config == null)
            {
                DrawMissingDebugHUDConfig();
                return;
            }

            SerializedObject serializedObject = GetDebugHUDSerializedObject(config);
            SerializedProperty toggleActionProperty = serializedObject.FindProperty("_toggleAction");

            serializedObject.UpdateIfRequiredOrScript();
            string serializedBeforeEdit = EditorJsonUtility.ToJson(config);
            EditorGUILayout.PropertyField(
                toggleActionProperty,
                new GUIContent("Toggle Action"),
                true);

            // Input SystemのPropertyDrawerは一部の操作を内部でApplyするため、未適用分だけを反映する。
            if (serializedObject.hasModifiedProperties) { serializedObject.ApplyModifiedProperties(); }

            // 展開や選択だけでは保存せず、Actionのシリアライズ内容が変わった場合だけ再構築する。
            if (serializedBeforeEdit == EditorJsonUtility.ToJson(config)) { return; }

            config.RebuildToggleActionSerializationState();
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            serializedObject.UpdateIfRequiredOrScript();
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

        /// <summary> DebugHUDConfigが未生成の場合に、生成を要求する導線を描画する。 </summary>
        private static void DrawMissingDebugHUDConfig()
        {
            EditorGUILayout.HelpBox(
                "DebugHUDConfig がまだ生成されていません。通常はEditor起動時に生成されます。",
                MessageType.Warning);

            if (!GUILayout.Button("設定アセットを生成")) { return; }

            if (!EditorOrchestrator.RequestPackageSetup())
            {
                Logger.LogDirect(
                    "Symphony Frameworkの初期化中のため、DebugHUDConfigの生成を要求できませんでした。",
                    LogKindEnum.Warning);
            }
        }

        #endregion
    }
}
