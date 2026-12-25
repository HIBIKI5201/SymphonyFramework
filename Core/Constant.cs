using System;

using UnityEngine.Scripting.APIUpdating;

namespace SymphonyFramework.Core
{
    /// <summary>
    ///     ランタイム用の定数値を持つ。
    /// </summary>
    // 6.x の名前（SymphonyFrameWork.Core）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Core",
        sourceAssembly: "SymphonyFrameWork.Core",
        sourceClassName: "SymphonyConstant")]
    public static class Constant
    {
        #region 外部向けAPI

        /// <summary> Unity Package Managerで使用するパッケージ名。 </summary>
        public const string SYMPHONY_PACKAGE = "symphonyframework";

        /// <summary> Frameworkの表示名およびAssets配下のルート名。 </summary>
        public const string SYMPHONY_FRAMEWORK = "SymphonyFramework";

        /// <summary> 開発用のログとツールをビルドへ含めるScripting Define Symbol。 </summary>
        /// <remarks>
        ///     EditorとDevelopment Buildではこのシンボルが無くても含まれる。
        ///     それ以外のビルドへ含めたい場合だけ、Player SettingsかBuild Profileへ追加する。
        /// </remarks>
        public const string DEBUG_SYMBOL = "SymphonyDebug";

        /// <summary> Frameworkのバージョン。 </summary>
        /// <remarks>
        ///     <c>package.json</c> の <c>version</c> と同じ値を持つ。Playerビルドに
        ///     <c>package.json</c> は含まれないため、実行時に読み取ることができない。
        ///     更新は <c>scripts/release_round.py bump</c> が行い、
        ///     <c>preflight</c> が <c>package.json</c> との一致を検査する。手で書き換えないこと。
        /// </remarks>
        public const string VERSION = "7.11.1";

        /// <summary> Runtime設定アセットを新しく作るディレクトリ。ビルドへはPreloaded Assetsとして同梱する。 </summary>
        public const string SETTINGS_RUNTIME_PATH = "Assets/Settings/" + SYMPHONY_FRAMEWORK;

        /// <summary> 7.5以前にRuntime設定アセットを配置していたResourcesディレクトリ。既にある設定は今もここから読む。 </summary>
        public const string RESOURCES_RUNTIME_PATH = "Assets/Resources/" + SYMPHONY_FRAMEWORK;

        // Editorのメニューとパスは EditorConstant が正本。Playerビルドに含まれる利用側コードを壊さないよう、値は直接書く。

        /// <summary> 旧位置のToolsメニュー基準パス。 </summary>
        [Obsolete("EditorConstant.TOOL_MENU_PATHを使用してください。8.0.0で削除します。")]
        public const string TOOL_MENU_PATH = "Tools/" + SYMPHONY_FRAMEWORK + "/";

        /// <summary> 旧位置の設定用Toolsメニュー基準パス。 </summary>
        [Obsolete("EditorConstant.TOOL_MENU_SETTING_PATHを使用してください。8.0.0で削除します。")]
        public const string TOOL_MENU_SETTING_PATH = "Tools/" + SYMPHONY_FRAMEWORK + "/Settings/";

        /// <summary> 旧位置のEditorWindowメニュー基準パス。 </summary>
        [Obsolete("EditorConstant.WINDOW_MENU_PATHを使用してください。8.0.0で削除します。")]
        public const string WINDOW_MENU_PATH = "Window/" + SYMPHONY_FRAMEWORK + "/";

#if UNITY_EDITOR
        /// <summary> 旧位置のFramework絶対パスの取得。 </summary>
        /// <returns> Frameworkルートフォルダの絶対パス。 </returns>
        [Obsolete("EditorConstant.GetFrameworkAbsolutePathを使用してください。8.0.0で削除します。")]
        public static string GetFrameworkAbsolutePath() => EditorConstant.GetFrameworkAbsolutePath();
#endif

        #endregion
    }
}
