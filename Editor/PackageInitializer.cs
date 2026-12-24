using System.IO;

using SymphonyFramework.Config;
using SymphonyFramework.Core;
using SymphonyFramework.Debugger;
using SymphonyFramework.ManuscriptModule;
using SymphonyFramework.PartituraModule;

using UnityEditor;
using UnityEngine.UIElements;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Config、生成enum、Editor用依存を初期化する。
    /// </summary>
    /// <remarks>
    ///     自動初期化属性を持たず、初期化順を管理するSymphonyEditorOrchestratorから明示的に呼び出す。
    /// </remarks>
    internal static class PackageInitializer
    {
        #region 外部向けAPI

        /// <summary>
        ///     Config、生成enum、Editor用セーブローダーを整備する。
        /// </summary>
        /// <returns> AssetDatabaseの更新が必要な変更を行った場合はtrue。 </returns>
        internal static bool Initialize()
        {
            // 以降のConfigの取得が、アセットの置き場によらず同じ探し方になるよう先に注入する。
            ConfigProvider.EditorConfigResolver = ConfigAssetLocator.Find;

            // 後続処理が参照するConfigを最初に生成し、Asset変更の有無をOrchestratorへ返す。
            bool hasAssetChanges = ConfigManager.AllConfigCheck();
            ConfigAssetLocator.SyncRegistration();

            // CoreはRuntimeのロガーを参照できない。Edit Modeで動くEditorウィンドウのCoreログも
            // 集約先へ載せるため、Runtimeの初期化を待たずここでも中継口へ注入する。
            LogRelay.ExceptionHandler = exception => Logger.LogException(exception);

            // Editor設定とAssetDatabase依存をRuntime側の差し替え口へ明示的に注入する。
            ApplyPartituraLogOptions();
            SymphonyFramework.Utility.VisualElement.EditorAssetLoader =
                AssetDatabase.LoadAssetAtPath<VisualTreeAsset>;
            Manuscript.ConfigureLoaderResolver(ResolveSaveDataLoader);

            // Config生成後にenumとAssembly Definitionを整え、必要なRefreshを同じ要求へ集約する。
            hasAssetChanges |= EnumInitialize();

            return hasAssetChanges;
        }

        /// <summary>
        ///     Editor用に注入したアセットローダーを解除する。
        /// </summary>
        internal static void Shutdown()
        {
            // assembly reload後に旧Editorアセンブリのデリゲートを残さない。
            SymphonyFramework.Utility.VisualElement.EditorAssetLoader = null;
            ConfigProvider.EditorConfigResolver = null;
            LogRelay.Reset();
        }

        /// <summary>
        ///     UserSettingsの設定値をRuntimeのPartituraログ設定へ注入する。
        /// </summary>
        internal static void ApplyPartituraLogOptions()
        {
            // 利用者ごとのEditor設定を読み、Runtime側がUnityEditorへ依存しない形で反映する。
            UserSettingConfig config =
                EditorConfigProvider.GetConfig<UserSettingConfig>();

            PartituraLogOption.IsSetInstanceLogEnabled =
                config.IsPartituraRegisterLogEnabled;
            PartituraLogOption.IsGetInstanceLogEnabled =
                config.IsPartituraGetLogEnabled;
            PartituraLogOption.IsDestroyInstanceLogEnabled =
                config.IsPartituraUnregisterLogEnabled;
        }

        #endregion

        #region 内部処理

        /// <summary>
        ///     自動生成enumとAssembly Definitionの配置・参照を整備する。
        /// </summary>
        /// <returns> AssetDatabaseの更新が必要な変更を行った場合はtrue。 </returns>
        private static bool EnumInitialize()
        {
            bool hasAssetChanges = false;

            // 利用側プロジェクトにenum出力先が無ければ、初回分をまとめて生成する。
            // 新規導入ではセットアップでenum自動生成を有効にするまで生成物を作らない。
            if (!Directory.Exists(EditorConstant.ENUM_PATH) && IsInitialEnumGenerationAllowed())
            {
                try
                {
                    AutoEnumGenerator.SceneListEnumGenerate(false);
                    AutoEnumGenerator.TagsEnumGenerate(false);
                    AutoEnumGenerator.LayersEnumGenerate(false);
                    AutoEnumGenerator.AudioEnumGenerate(false);
                }
                catch (IOException)
                {
                    // 生成側がエラーログを残している。enumが書けないだけでEditorの初期化全体を止めない。
                }

                hasAssetChanges = true;
            }

            // Package導入時の読み取り専用領域にenumを残さず、Assets側の生成物だけを正本にする。
            string path = $"Packages/{Constant.SYMPHONY_PACKAGE}/Enum";
            if (Directory.Exists(path))
            {
                FileUtil.DeleteFileOrDirectory(path);
                FileUtil.DeleteFileOrDirectory(path + ".meta");
                hasAssetChanges = true;
            }

            // 生成物のasmdefからFramework本体を参照する向きへ揃える。
            // 6.19.0以前はFramework本体が生成物を参照していたため、その参照を外さないと循環する。
            string enumAsmdefPath = EditorConstant.ENUM_PATH + "/SymphonyFramework.Enum.asmdef";
            string mainAsmdefPath = EditorConstant.FRAMEWORK_PATH + "/SymphonyFramework.asmdef";
            hasAssetChanges |= AssemblyGenerator.RemoveAssemblyReference(mainAsmdefPath, enumAsmdefPath);
            if (File.Exists(enumAsmdefPath))
            {
                string previousEnumAsmdef = File.ReadAllText(enumAsmdefPath);
                AssemblyGenerator.AddAsssemblyReference(enumAsmdefPath, mainAsmdefPath);
                hasAssetChanges |= previousEnumAsmdef != File.ReadAllText(enumAsmdefPath);
            }

            // 6.19.0以前のポーズカテゴリー専用asmdefを外し、生成物を自動生成enumのアセンブリへまとめる。
            hasAssetChanges |= PauseCategoryGenerator.MigrateLegacyAssembly();

            return hasAssetChanges;
        }

        /// <summary>
        ///     自動生成enumの初回生成を行ってよいかを返す。
        /// </summary>
        /// <returns> セットアップが完了しており、enum自動生成が有効な場合はtrue。 </returns>
        private static bool IsInitialEnumGenerationAllowed()
        {
            return FeatureSetupInitializer.IsSetupCompleted()
                && EditorFeatureUtility.IsEnabled(EditorFeatureKindEnum.AutoEnumGenerator);
        }

        /// <summary>
        ///     Editor上の現在のConfigからセーブデータローダーを解決する。
        /// </summary>
        /// <returns> Configで選択されたローダー。未設定の場合は既定のローダー。 </returns>
        private static LoaderStrategy ResolveSaveDataLoader()
        {
            // Configがまだ利用できない場合も、既定のJSONローダーでEditor上の保存処理を成立させる。
            SaveDataConfig config =
                ConfigProvider.GetConfig<SaveDataConfig>();
            return config?.Loader ?? new JsonUtilityLoaderStrategy();
        }

        #endregion
    }
}
