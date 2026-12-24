using System;
using System.IO;

using SymphonyFramework.Config;
using SymphonyFramework.Core;

using UnityEditor;
using UnityEngine;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     機能設定アセットの初期状態を決めて生成し、セットアップ未完了ならセットアップウィンドウの表示を予約する。
    /// </summary>
    /// <remarks>
    ///     自動初期化属性を持たず、<see cref="ConfigManager"/> と <see cref="EditorOrchestrator"/> から明示的に呼び出す。
    /// </remarks>
    internal static class FeatureSetupInitializer
    {
        #region 外部向けAPI

        /// <summary>
        ///     機能設定アセットが無ければ、新規導入か既存プロジェクトの更新かを判定して生成する。
        /// </summary>
        /// <remarks>
        ///     判定は旧来のRuntime設定アセットの有無で行うため、それらを生成する前に呼ぶ。
        /// </remarks>
        /// <returns> アセットを生成した場合はtrue。 </returns>
        internal static bool EnsureConfig()
        {
            string path = ConfigProvider.GetFullPath<FeatureConfig>();
            // 初回クローン直後など未インポート時は LoadAssetAtPath が null を返すため、File.Exists も併用する。
            bool hasFeatureConfig = AssetDatabase.LoadAssetAtPath<FeatureConfig>(path) != null || File.Exists(path);
            FeatureSetupDecisionEnum decision =
                FeatureSetupPolicy.Decide(hasFeatureConfig, HasAnyLegacyConfig());

            if (decision == FeatureSetupDecisionEnum.AlreadyDecided) { return false; }

            // 新規のアセットは全機能無効・セットアップ未完了の既定値で始まる。
            FeatureConfig config = ScriptableObject.CreateInstance<FeatureConfig>();
            if (decision == FeatureSetupDecisionEnum.Upgrade)
            {
                // 機能設定を導入する前から全機能が動いていたプロジェクトでは、挙動を変えない。
                WriteSelection(config, FeatureSelection.CreateAll(), true);
            }
            else
            {
                // 新規導入ではEditor機能も無効で始め、セットアップで選んだものだけを有効にする。
                foreach (EditorFeatureKindEnum kind in EditorFeatureUtility.AllKinds)
                {
                    EditorFeatureUtility.SetEnabled(kind, false);
                }
            }

            Directory.CreateDirectory(Constant.RESOURCES_RUNTIME_PATH);
            AssetDatabase.CreateAsset(config, path);
            AssetDatabase.SaveAssets();
            Logger.LogDirect(decision == FeatureSetupDecisionEnum.Upgrade
                ? $"'{path}' を作成しました。既存プロジェクトのため、全機能を有効にしています。"
                : $"'{path}' を作成しました。Window > SymphonyFramework > Setup で使う機能を選んでください。");
            return true;
        }

        /// <summary>
        ///     現在の機能設定アセットを取得する。
        /// </summary>
        /// <returns> 機能設定アセット。まだ無い場合はnull。 </returns>
        internal static FeatureConfig LoadConfig()
        {
            return AssetDatabase.LoadAssetAtPath<FeatureConfig>(ConfigProvider.GetFullPath<FeatureConfig>());
        }

        /// <summary>
        ///     セットアップが完了しているかを返す。
        /// </summary>
        /// <remarks>
        ///     機能設定アセットが無い場合は、全機能が有効な従来の状態とみなして完了扱いにする。
        /// </remarks>
        /// <returns> 完了している場合はtrue。 </returns>
        internal static bool IsSetupCompleted()
        {
            FeatureConfig config = LoadConfig();
            return config == null || config.IsSetupCompleted;
        }

        /// <summary>
        ///     選択したモジュールの組を機能設定アセットへ保存する。
        /// </summary>
        /// <param name="config"> 保存先の機能設定アセット。 </param>
        /// <param name="selection"> 保存するモジュールの組。 </param>
        /// <param name="markSetupCompleted"> セットアップ完了の印を付ける場合はtrue。 </param>
        internal static void WriteSelection(
            FeatureConfig config,
            FeatureSelection selection,
            bool markSetupCompleted)
        {
            if (config == null) { throw new ArgumentNullException(nameof(config)); }
            if (selection == null) { throw new ArgumentNullException(nameof(selection)); }

            using SerializedObject serializedConfig = new(config);
            serializedConfig.Update();
            for (int i = 0; i < FeatureSelection.AllKinds.Count; i++)
            {
                FeatureKindEnum kind = FeatureSelection.AllKinds[i];
                serializedConfig.FindProperty(FeatureConfig.GetFieldName(kind)).boolValue =
                    selection.IsEnabled(kind);
            }

            if (markSetupCompleted)
            {
                serializedConfig.FindProperty(FeatureConfig.SETUP_COMPLETED_FIELD).boolValue = true;
            }

            serializedConfig.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);
        }

        /// <summary>
        ///     セットアップ未完了なら、このEditorセッションで1回だけセットアップウィンドウを開く予約をする。
        /// </summary>
        internal static void Initialize()
        {
            // CIなどのバッチ実行ではウィンドウを開かない。
            if (Application.isBatchMode) { return; }

            // スクリプトの再コンパイルのたびに開き直さないよう、Editorセッションごとに1回だけにする。
            if (SessionState.GetBool(SESSION_KEY_WINDOW_SHOWN, false)) { return; }

            if (IsSetupCompleted()) { return; }

            EditorApplication.delayCall -= OpenSetupWindowHandler;
            EditorApplication.delayCall += OpenSetupWindowHandler;
        }

        /// <summary>
        ///     未実行の表示予約を取り消す。
        /// </summary>
        internal static void Shutdown()
        {
            // assembly reload前に旧アセンブリのcallbackを残さない。
            EditorApplication.delayCall -= OpenSetupWindowHandler;
        }

        #endregion

        #region 内部処理

        private const string SESSION_KEY_WINDOW_SHOWN = "SymphonyFramework.SetupWindowShown";

        /// <summary>
        ///     予約したセットアップウィンドウを開く。
        /// </summary>
        private static void OpenSetupWindowHandler()
        {
            EditorApplication.delayCall -= OpenSetupWindowHandler;

            // 予約から実行までの間に別の経路で完了した場合は開かない。
            if (IsSetupCompleted()) { return; }

            SessionState.SetBool(SESSION_KEY_WINDOW_SHOWN, true);
            SetupWindow.ShowWindow();
        }

        /// <summary>
        ///     機能設定より前から存在するRuntime設定アセットが1つでもあるかを返す。
        /// </summary>
        private static bool HasAnyLegacyConfig()
        {
            return Exists<SceneLoadConfig>()
                || Exists<AudioConfig>()
                || Exists<SaveDataConfig>()
                || Exists<DebugHUDConfig>();

            static bool Exists<T>() where T : ScriptableObject
            {
                string configPath = ConfigProvider.GetFullPath<T>();
                return configPath != null
                    && (AssetDatabase.LoadAssetAtPath<T>(configPath) != null || File.Exists(configPath));
            }
        }

        #endregion
    }
}
