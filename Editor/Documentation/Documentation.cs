using SymphonyFramework.Core;
using SymphonyFramework.Debugger;

using UnityEditor;

using UnityEngine;
using UnityEngine.Scripting.APIUpdating;


using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Frameworkのドキュメントをブラウザで開く。
    /// </summary>
    /// <remarks> 同梱HTMLが見つからない場合はGitHub上の正本Markdownへ切り替える。 </remarks>
    // 6.x の名前（SymphonyFrameWork.Editor）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Editor",
        sourceAssembly: "SymphonyFrameWork.Editor",
        sourceClassName: "SymphonyDocumentation")]
    public static class Documentation
    {
        #region 外部向けAPI

        /// <summary> ドキュメント表示のメニュー名。 </summary>
        public const string MENU_NAME = "Documentation";

        /// <summary>
        ///     指定したページをブラウザで開く。
        /// </summary>
        /// <param name="page"> 開くドキュメントページ。 </param>
        /// <remarks>
        ///     例外を投げない。Editorの補助機能であり、ドキュメントを開けないことで
        ///     利用側の作業を止めないため、失敗はConsoleへのログで通知する。
        /// </remarks>
        public static void Open(DocumentPageEnum page)
        {
            // 未定義のページは誤ったURLを開かず、呼び出し側が特定できるエラーとして記録する。
            if (!DocumentPathResolver.TryGetDocumentName(page, out _))
            {
                Logger.LogDirect(
                    $"[{Constant.SYMPHONY_FRAMEWORK}] "
                    + $"ドキュメントページ '{page}' に対応する文書がありません。", LogKindEnum.Error);
                return;
            }

            // Package導入とAssets直置きのどちらでも、実際に検出したFrameworkルートから探す。
            string frameworkRoot = EditorConstant.GetFrameworkAbsolutePath();

            // オフラインでも参照できる同梱HTMLを優先し、存在する場合はそこで完了する。
            if (DocumentPathResolver.TryResolveLocalPath(frameworkRoot, page, out string localPath))
            {
                Application.OpenURL(DocumentPathResolver.ToFileUrl(localPath));
                return;
            }

            // 同梱HTMLを解決できない環境では、利用者が文書へ到達できるGitHubの正本へ切り替える。
            string fallbackUrl = DocumentPathResolver.ResolveFallbackUrl(page);

            Logger.LogDirect(
                $"[{Constant.SYMPHONY_FRAMEWORK}] "
                + $"同梱ドキュメントが見つかりません。GitHubの正本を開きます: {fallbackUrl}", LogKindEnum.Warning);

            Application.OpenURL(fallbackUrl);
        }

        #endregion

        #region 内部処理

        /// <summary>
        ///     ドキュメントの索引をブラウザで開く。
        /// </summary>
        [MenuItem(EditorConstant.WINDOW_MENU_PATH + MENU_NAME, priority = 1)]
        private static void OpenIndex()
        {
            Open(DocumentPageEnum.Index);
        }

        #endregion
    }
}
