#if UNITY_EDITOR
using System;
using System.IO;

using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace SymphonyFramework.Core
{
    /// <summary>
    ///     エディタ用の定数値を持つ。
    /// </summary>
    // 6.x の名前（SymphonyFrameWork.Core）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Core",
        sourceAssembly: "SymphonyFrameWork.Core",
        sourceClassName: "EditorSymphonyConstant")]
    public static class EditorConstant
    {
        #region 外部向けAPI

        /// <summary>
        ///     FrameworkがPackage Managerから導入されているかを判定する。
        /// </summary>
        /// <returns> Package導入時はtrue。Assets直置きの場合はfalse。 </returns>
        public static bool IsPackage()
        {
            // 導入形態が変わるとアセンブリが再読み込みされるため、判定は1回で足りる。
            _isPackage ??= PackageInfo.FindForAssembly(typeof(EditorConstant).Assembly) != null;
            return _isPackage.Value;
        }

        /// <summary>
        ///     指定したソースファイルのパスがAssets配下に無いかを判定する。
        /// </summary>
        /// <param name="sourceFilePath"> 判定するソースファイルのパス。 </param>
        /// <returns> Assets配下に無い場合はtrue。 </returns>
        [Obsolete("引数の無い" + nameof(IsPackage) + "を使用してください。8.0.0で削除します。")]
        public static bool IsPackage(string sourceFilePath) =>
            !sourceFilePath.Replace('\\', '/').Contains("/Assets/");

        /// <summary>
        ///     Frameworkの絶対パスを取得する。
        /// </summary>
        /// <remarks> UPM経由とAssets直置きの両方に対応する。 </remarks>
        /// <returns> Frameworkルートフォルダの絶対パス。 </returns>
        public static string GetFrameworkAbsolutePath()
        {
            // UPMが解決した配置先を優先し、PackageCache内の実ファイルへ到達できるようにする。
            PackageInfo packageInfo = PackageInfo.FindForAssembly(typeof(EditorConstant).Assembly);
            if (packageInfo != null) { return packageInfo.resolvedPath; }

            // UPMで解決できない場合は、開発用にAssets直下へ配置されているとみなす。
            return Path.Combine(Application.dataPath, Constant.SYMPHONY_FRAMEWORK);
        }

        /// <summary> アセットまたはパッケージのルートパス。Package導入時は仮想パス、Assets直置き時は実配置を返す。 </summary>
        public static string FRAMEWORK_PATH => IsPackage()
            ? "Packages/" + Constant.SYMPHONY_PACKAGE
            : "Assets/" + Constant.SYMPHONY_FRAMEWORK;

        // メニューのパス。

        /// <summary> FrameworkのToolsメニュー基準パス。 </summary>
        public const string TOOL_MENU_PATH = "Tools/" + Constant.SYMPHONY_FRAMEWORK + "/";

        /// <summary> Framework設定用Toolsメニューの基準パス。 </summary>
        public const string TOOL_MENU_SETTING_PATH = TOOL_MENU_PATH + "Settings/";

        /// <summary> FrameworkのEditorWindowメニュー基準パス。 </summary>
        public const string WINDOW_MENU_PATH = "Window/" + Constant.SYMPHONY_FRAMEWORK + "/";

        // 自動生成物のパス。

        /// <summary> Editor用設定アセットの出力ディレクトリ。 </summary>
        public const string RESOURCES_EDITOR_PATH = "Assets/Editor/" + Constant.SYMPHONY_FRAMEWORK + "/Configs";

        /// <summary> 自動生成enumの出力ディレクトリ。 </summary>
        public const string ENUM_PATH = "Assets/Scripts/" + Constant.SYMPHONY_FRAMEWORK;

        /// <summary> Debugログファイルのプロジェクトルート相対パス。 </summary>
        public const string DEBUG_LOG_FILE_PATH =
            "Library/" + Constant.SYMPHONY_FRAMEWORK + "/Cache/Log.txt";

        /// <summary> Asset Store Toolsの既定ルートパス。 </summary>
        public const string ASSET_STORE_TOOLS_PATH = "Assets/AssetStoreTools";

        /// <summary> パッケージ化設定ファイルの名前。対象フォルダ直下に置かれる。 </summary>
        public const string ASSET_STORE_TOOLS_CONFIG_FILE_NAME = "PackagerConfig.json";

        /// <summary> ディレクトリごとの現在リビジョンを持つバージョンログの名前。対象フォルダ直下に置かれる。 </summary>
        public const string ASSET_STORE_TOOLS_VERSION_LOG_FILE_NAME = "PackageVersions.json";

        /// <summary> 出力時のリビジョンを記録するファイルの名前。各パッケージ対象ディレクトリ直下に置かれる。 </summary>
        public const string ASSET_STORE_TOOLS_EXPORTED_VERSION_FILE_NAME = "ExportedVersion.json";

        /// <summary> 出力したパッケージ名とリビジョンの一覧の名前。出力先フォルダに置かれる。 </summary>
        public const string ASSET_STORE_TOOLS_MANIFEST_FILE_NAME = "PackageManifest.json";

        /// <summary> 管理ウィンドウ用UI Toolkitアセットの基準パス。 </summary>
        public static string UITK_PATH => FRAMEWORK_PATH + "/Editor/Administrator/UITK/";

        // Setting Provider。

        /// <summary> パッケージ固有のProjectSettingsファイルを保存する基準パス。 </summary>
        public const string PROJECT_SETTING_FILE_PATH = "ProjectSettings/Packages/" + Constant.SYMPHONY_PACKAGE + "/";

        /// <summary> 綴りを誤った旧名。 </summary>
        [Obsolete(nameof(PROJECT_SETTING_FILE_PATH) + "を使用してください。8.0.0で削除します。")]
        public const string PROJCET_SETTING_FILE_PATH = PROJECT_SETTING_FILE_PATH;

        /// <summary> 開発者ごとのFramework設定ファイルを保存する基準パス。 </summary>
        public const string USER_SETTING_FILE_PATH = "UserSettings/" + Constant.SYMPHONY_FRAMEWORK + "/";

        /// <summary> Unity Project Settings内の設定項目基準パス。 </summary>
        public const string PROJECT_SETTING_PATH = "Project/";

        // Enumの名前。

        /// <summary> オーディオグループenumの基底ファイル名。 </summary>
        public const string AudioGroupTypeEnumName = "AudioGroupType";

        /// <summary> シーン一覧enumの基底ファイル名。 </summary>
        public const string SceneListEnumFileName = "SceneList";

        /// <summary> タグenumの基底ファイル名。 </summary>
        public const string TagsEnumFileName = "Tags";

        /// <summary> レイヤーenumの基底ファイル名。 </summary>
        public const string LayersEnumFileName = "Layers";

        #endregion

        #region 内部処理

        private static bool? _isPackage;

        /// <summary>
        ///     Debugログファイルの絶対パスを解決する。
        /// </summary>
        /// <param name="assetsPath"> プロジェクトのAssetsディレクトリ絶対パス。 </param>
        /// <returns> Debugログファイルの絶対パス。 </returns>
        internal static string ResolveDebugLogFileAbsolutePath(string assetsPath)
        {
            // Assetsの親をプロジェクトルートとし、公開した相対パスを絶対パスへ変換する。
            string projectRootPath = Path.GetFullPath(Path.Combine(assetsPath, ".."));
            return Path.GetFullPath(Path.Combine(projectRootPath, DEBUG_LOG_FILE_PATH));
        }

        #endregion
    }
}
#endif
