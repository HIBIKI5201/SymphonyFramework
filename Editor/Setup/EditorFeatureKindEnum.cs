namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     セットアップで有効・無効を切り替えるEditor機能。
    /// </summary>
    internal enum EditorFeatureKindEnum
    {
        #region 外部向けAPI

        /// <summary> タグ・レイヤー・シーン一覧からのenum自動生成。 </summary>
        AutoEnumGenerator,

        /// <summary> ビルド前のUXML依存とフォント設定の検証。 </summary>
        BuildValidation,

        #endregion
    }
}
