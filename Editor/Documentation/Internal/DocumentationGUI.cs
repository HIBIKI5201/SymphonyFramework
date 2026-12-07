using UnityEngine.UIElements;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     管理パネルへ、対応するドキュメントを開くボタンを配置する。
    /// </summary>
    internal static class DocumentationGUI
    {
        #region 外部向けAPI

        /// <summary> 管理パネルのUXMLが持つ、ドキュメントを開くボタンの要素名。 </summary>
        internal const string DOCUMENT_BUTTON_NAME = "button-document";

        /// <summary>
        ///     UXMLから生成された管理パネルのボタンへ、ドキュメントを開く操作を結び付ける。
        /// </summary>
        /// <param name="container"> UXMLから生成されたルート要素。 </param>
        /// <param name="page"> ボタンから開くドキュメントページ。 </param>
        /// <remarks>
        ///     購読先のButtonはパネルと寿命を共にするため、匿名ラムダで購読してよい。
        ///     UXMLが差し替わってボタンが無くなっても、パネルの初期化を落とさない。
        /// </remarks>
        internal static void BindOpenButton(VisualElement container, DocumentPageEnum page)
        {
            Button button = container?.Q<Button>(DOCUMENT_BUTTON_NAME);

            // UXMLが差し替わってボタンが無い場合も、管理パネル自体の初期化は継続する。
            if (button == null) { return; }

            // ボタンはパネルと寿命を共にするため、匿名ラムダの購読解除は不要とする。
            button.clicked += () => Documentation.Open(page);
        }

        #endregion
    }
}
