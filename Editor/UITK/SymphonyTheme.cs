using SymphonyFramework.Core;

using UnityEditor;
using UnityEngine.UIElements;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Editor画面が共有するテーマ（SymphonyTheme.uss）の読み込みと、共通部品の生成を提供する。
    /// </summary>
    /// <remarks>
    ///     UXMLから構築する画面は <c>Style</c> 要素で、C#から構築する画面はこの型でテーマを適用する。
    ///     どちらも同じUSSを参照し、配色と部品の見た目を1か所で管理する。
    /// </remarks>
    internal static class SymphonyTheme
    {
        #region 外部向けAPI

        /// <summary> ルート要素へ付けるclass名。 </summary>
        internal const string ROOT_CLASS = "symphony-root";

        /// <summary> テーマUSSのアセットパス。パッケージ導入とAssets直置きの双方で解決する。 </summary>
        internal static string StyleSheetPath =>
            EditorConstant.FRAMEWORK_PATH + "/Editor/UITK/SymphonyTheme.uss";

        /// <summary>
        ///     テーマUSSを読み込む。
        /// </summary>
        /// <returns> 読み込んだStyleSheet。見つからない場合はnull。 </returns>
        internal static StyleSheet LoadStyleSheet()
        {
            return AssetDatabase.LoadAssetAtPath<StyleSheet>(StyleSheetPath);
        }

        /// <summary>
        ///     ルート要素へテーマを適用する。
        /// </summary>
        /// <param name="root"> テーマを適用する要素。 </param>
        /// <returns> USSを読み込めた場合はtrue。 </returns>
        internal static bool Apply(VisualElement root)
        {
            if (root == null) { return false; }

            // USSが見つからなくても画面の構築は続け、配色だけがUnity標準へ戻るようにする。
            root.AddToClassList(ROOT_CLASS);
            StyleSheet styleSheet = LoadStyleSheet();
            if (styleSheet == null) { return false; }

            if (!root.styleSheets.Contains(styleSheet)) { root.styleSheets.Add(styleSheet); }

            return true;
        }

        /// <summary>
        ///     画面上部の見出しを生成する。
        /// </summary>
        /// <param name="title"> 見出しの文字列。 </param>
        /// <param name="caption"> 右側に添える補足。nullの場合はフレームワークのバージョン。 </param>
        /// <returns> 生成した見出し要素。 </returns>
        internal static VisualElement CreateHeader(string title, string caption = null)
        {
            VisualElement header = new();
            header.AddToClassList("symphony-header");

            Label titleLabel = new(title);
            titleLabel.AddToClassList("symphony-header__title");
            header.Add(titleLabel);

            Label captionLabel = new(caption ?? "v" + Constant.VERSION);
            captionLabel.AddToClassList("symphony-header__version");
            header.Add(captionLabel);

            return header;
        }

        /// <summary>
        ///     見出しとドキュメントボタンを持つカードを生成する。
        /// </summary>
        /// <param name="title"> カードの見出し。 </param>
        /// <param name="page"> ドキュメントボタンから開くページ。nullの場合はボタンを置かない。 </param>
        /// <returns> 生成したカード。子要素はこの要素へ追加する。 </returns>
        internal static VisualElement CreateCard(string title, DocumentPageEnum? page = null)
        {
            VisualElement card = new();
            card.AddToClassList("base");
            card.AddToClassList("symphony-card");

            if (page.HasValue)
            {
                DocumentPageEnum documentPage = page.Value;
                Button documentButton = new(() => Documentation.Open(documentPage))
                {
                    text = DOCUMENT_BUTTON_LABEL,
                    name = DocumentationGUI.DOCUMENT_BUTTON_NAME,
                };
                documentButton.AddToClassList("document-button");
                card.Add(documentButton);
            }

            Label titleLabel = new(title);
            titleLabel.AddToClassList("symphony-section-title");
            card.Add(titleLabel);

            return card;
        }

        /// <summary>
        ///     説明文を補足ボックスとして生成する。
        /// </summary>
        /// <param name="text"> 表示する文字列。 </param>
        /// <param name="isWarning"> 注意として強調する場合はtrue。 </param>
        /// <returns> 生成した要素。 </returns>
        internal static Label CreateHelp(string text, bool isWarning = false)
        {
            Label help = new(text);
            help.AddToClassList("symphony-help");
            if (isWarning) { help.AddToClassList("symphony-help--warning"); }

            return help;
        }

        /// <summary>
        ///     テーマのボタンを生成する。
        /// </summary>
        /// <param name="text"> ボタンの文字列。 </param>
        /// <param name="clicked"> 押下時の処理。 </param>
        /// <param name="isPrimary"> 主操作として強調する場合はtrue。 </param>
        /// <returns> 生成したボタン。 </returns>
        internal static Button CreateButton(string text, System.Action clicked, bool isPrimary = false)
        {
            Button button = new(clicked) { text = text };
            button.AddToClassList("button");
            if (isPrimary) { button.AddToClassList("button--primary"); }

            return button;
        }

        #endregion

        #region 内部処理

        private const string DOCUMENT_BUTTON_LABEL = "ドキュメント";

        #endregion
    }
}
