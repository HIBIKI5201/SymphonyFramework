using System;

using UnityEditor;
using UnityEngine.UIElements;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Project Settingsの各画面を、共通テーマのUI Toolkitで組み立てる部品を提供する。
    /// </summary>
    /// <remarks>
    ///     各SettingsProviderは <c>activateHandler</c> でこの部品を使ってページを構築する。
    ///     見出し、カード、補足、ボタンの見た目は <see cref="SymphonyTheme" /> と同じUSSで決まる。
    /// </remarks>
    internal static class SettingsPageUtility
    {
        #region 外部向けAPI

        /// <summary> 外部の変更を取り込むための確認間隔（ミリ秒）。 </summary>
        internal const long WATCH_INTERVAL_MS = 300;

        /// <summary>
        ///     ルート要素へテーマを適用し、見出しとドキュメントボタンを置いたページを作る。
        /// </summary>
        /// <param name="root"> SettingsProviderから渡されるルート要素。 </param>
        /// <param name="title"> ページの見出し。 </param>
        /// <param name="page"> ドキュメントボタンから開くページ。 </param>
        /// <returns> 本文を追加する要素。 </returns>
        internal static VisualElement CreatePage(VisualElement root, string title, DocumentPageEnum page)
        {
            if (root == null) { throw new ArgumentNullException(nameof(root)); }

            root.Clear();
            SymphonyTheme.Apply(root);
            root.style.flexGrow = 1;

            // 横方向は画面幅へ収め、横スクロールバーを出さない。
            ScrollView scrollView = new(ScrollViewMode.Vertical)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
            };
            scrollView.style.flexGrow = 1;
            root.Add(scrollView);

            VisualElement header = SymphonyTheme.CreateHeader(title);
            Button documentButton = new(() => Documentation.Open(page))
            {
                text = "ドキュメント",
                name = DocumentationGUI.DOCUMENT_BUTTON_NAME,
            };
            documentButton.AddToClassList("document-button");
            documentButton.style.alignSelf = Align.Center;
            documentButton.style.marginLeft = 8;
            header.Add(documentButton);
            scrollView.Add(header);

            return scrollView;
        }

        /// <summary>
        ///     見出し付きのカードを作って親へ追加する。
        /// </summary>
        /// <param name="parent"> 追加先。 </param>
        /// <param name="title"> カードの見出し。 </param>
        /// <returns> 追加したカード。 </returns>
        internal static VisualElement AddSection(VisualElement parent, string title)
        {
            VisualElement card = SymphonyTheme.CreateCard(title);
            parent.Add(card);
            return card;
        }

        /// <summary>
        ///     ボタンを横に並べる行を作る。
        /// </summary>
        /// <param name="buttons"> 並べるボタン。 </param>
        /// <returns> 作った行。 </returns>
        internal static VisualElement CreateButtonRow(params Button[] buttons)
        {
            VisualElement row = new();
            row.AddToClassList("symphony-button-row");
            foreach (Button button in buttons) { row.Add(button); }

            return row;
        }

        /// <summary>
        ///     対象のシリアライズ内容が変わったときに通知する。
        /// </summary>
        /// <remarks>
        ///     <para>
        ///         IMGUIのPropertyDrawer（Input SystemのActionやSerializeReferenceの選択）は、
        ///         バインドしたSerializedObjectを経由せずに値を適用することがある。
        ///         どの経路で変わっても拾えるよう、シリアライズ結果を一定間隔で比べる。
        ///     </para>
        ///     <para>
        ///         確認は <paramref name="owner" /> のスケジューラーで行うため、ページが閉じれば止まる。
        ///     </para>
        /// </remarks>
        /// <param name="owner"> 確認の寿命を持つ要素。 </param>
        /// <param name="target"> 監視する対象。 </param>
        /// <param name="changed"> 変化したときの処理。 </param>
        /// <returns> 現在の内容を基準として取り込み直す処理。保存などで自分が変更した直後に呼ぶ。 </returns>
        internal static Action WatchSerializedChanges(
            VisualElement owner,
            UnityEngine.Object target,
            Action changed)
        {
            string snapshot = target != null ? EditorJsonUtility.ToJson(target) : string.Empty;

            owner.schedule.Execute(() =>
            {
                if (target == null) { return; }

                string current = EditorJsonUtility.ToJson(target);
                if (current == snapshot) { return; }

                snapshot = current;
                changed?.Invoke();

                // 通知先の保存処理がシリアライズ内容を整えた場合も、その結果を基準にする。
                snapshot = EditorJsonUtility.ToJson(target);
            }).Every(WATCH_INTERVAL_MS);

            return () => snapshot = target != null ? EditorJsonUtility.ToJson(target) : string.Empty;
        }

        #endregion
    }
}
