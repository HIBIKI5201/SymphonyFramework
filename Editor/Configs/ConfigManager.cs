using System;
using System.IO;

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
    ///     設定アセットの存在を保証する。
    /// </summary>
    // 6.x の名前（SymphonyFrameWork.Editor）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Editor",
        sourceAssembly: "SymphonyFrameWork.Editor",
        sourceClassName: "SymphonyConfigManager")]
    public static class ConfigManager
    {
        #region 外部向けAPI

        /// <summary>
        ///     Runtime用とEditor用のすべての設定アセットが存在することを保証する。
        /// </summary>
        /// <returns> AssetDatabaseの更新が必要な変更を行った場合はtrue。 </returns>
        internal static bool AllConfigCheck()
        {
            // 戻り値はAssetDatabaseへ追加するRuntime設定だけを表し、ScriptableSingletonの取得は含めない。
            bool hasAssetChanges = false;

            // PackageInitializerの起動時処理に加え、SaveData設定画面で不足を検出した場合もこの生成処理へ到達する。
            // Runtime設定はResources配下、共有Editor設定はProjectSettings/Packages配下へ保存する。
            // 機能設定は旧来のRuntime設定の有無で新規導入かを判定するため、それらを生成する前に整える。
            hasAssetChanges |= FeatureSetupInitializer.EnsureConfig();

            hasAssetChanges |= FileCheck<SceneLoadConfig>();
            hasAssetChanges |= FileCheck<AudioConfig>();
            hasAssetChanges |= FileCheck<SaveDataConfig>();
            hasAssetChanges |= FileCheck<DebugHUDConfig>();

            // 個人設定はEditorPrefsではなく、UserSettings/SymphonyFramework配下へ保存する。
            // ScriptableSingletonはinstanceの取得時に既存アセットをロードし、無ければ保存可能なインスタンスを用意する。
            CreateUserSettingFolder();
            EditorFileCheck<AutoEnumGeneratorConfig>();
            EditorFileCheck<UserSettingConfig>();

            return hasAssetChanges;
        }

        #endregion

        #region 内部処理

        /// <summary>
        ///     Resources内のRuntime設定アセットが存在することを保証する。
        /// </summary>
        /// <typeparam name="T"> 存在を保証するRuntime設定アセットの型。 </typeparam>
        /// <returns> 設定アセットまたは配置先フォルダを生成した場合はtrue。 </returns>
        private static bool FileCheck<T>() where T : ScriptableObject
        {
            string path = ConfigProvider.GetFullPath<T>();
            // Config型に対応する既知の保存先が無い場合は、推測したパスへ生成しない。
            if (path == null)
            {
                Logger.LogDirect(typeof(T).Name + " doesn't exist!", LogKindEnum.Warning);
                return false;
            }

            // 既存アセットがある場合はシリアライズ済みの設定値を維持する。
            // 初回クローン直後（Library未構築時）は未インポートのため LoadAssetAtPath が null を返すことがあるため、
            // ディスク上の存在確認も併用し、既存ファイルの上書きを防ぐ。
            if (AssetDatabase.LoadAssetAtPath<T>(path) != null || File.Exists(path)) { return false; }

            string directory = Constant.RESOURCES_RUNTIME_PATH;

            // 初回導入時でもアセットを配置できるよう、Resourcesの保存先を先に用意する。
            CreateResourcesFolder(directory);

            // 新規設定をResourcesへ作成し、AssetDatabaseへ永続化してから完了を通知する。
            T asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();

            Logger.LogDirect($"'{path}' に新しい {typeof(T).Name} を作成しました。");
            return true;
        }

        /// <summary>
        ///     Editor用ScriptableSingletonを取得して必要に応じて生成する。
        /// </summary>
        private static void EditorFileCheck<T>() where T : ScriptableSingleton<T>
        {
            _ = EditorConfigProvider.GetConfig<T>();
        }

        /// <summary>
        ///     Resourcesの設定保存先が無ければ生成する。
        /// </summary>
        private static void CreateResourcesFolder(string resourcesPath)
        {
            // 保存先が既にある場合は、ファイルシステムへ不要な変更を加えない。
            if (Directory.Exists(resourcesPath)) { return; }

            Directory.CreateDirectory(resourcesPath);
        }

        /// <summary>
        ///     UserSettings内にFramework設定の保存先フォルダを生成する。
        /// </summary>
        private static void CreateUserSettingFolder()
        {
            // 個人設定はバージョン管理対象外のUserSettingsへ置き、共有設定と混在させない。
            try
            {
                Directory.CreateDirectory(EditorConstant.USER_SETTING_FILE_PATH);
            }
            catch (Exception exception)
            {
                Logger.LogDirect(
                    $"[{nameof(ConfigManager)}] UserSettingsの保存先を生成できませんでした。" +
                    $" path: '{EditorConstant.USER_SETTING_FILE_PATH}', reason: '{exception.Message}'", LogKindEnum.Warning);
            }
        }

        #endregion
    }
}
