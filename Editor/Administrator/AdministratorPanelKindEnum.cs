namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Symphony Administratorに並ぶパネルの種類。
    /// </summary>
    /// <remarks> 表示設定の保存キーに名前を使うため、既存の値の名前は変えない。 </remarks>
    internal enum AdministratorPanelKindEnum
    {
        #region 外部向けAPI

        /// <summary> ポーズ状態。 </summary>
        Fermata,

        /// <summary> 登録済みインスタンス。 </summary>
        Partitura,

        /// <summary> シーンのロード状態。 </summary>
        Attacca,

        /// <summary> シーンブロックのロード状態。 </summary>
        Suite,

        /// <summary> セーブデータ。 </summary>
        Manuscript,

        /// <summary> オーディオグループと音量。 </summary>
        Sonority,

        /// <summary> Debug HUD。 </summary>
        DebugHUD,

        /// <summary> 有効な機能の一覧。 </summary>
        Features,

        /// <summary> enumの自動生成。 </summary>
        AutoEnumGenerator,

        /// <summary> ビルド前検証。 </summary>
        BuildValidation,

        /// <summary> Framework配下のアセット保護。 </summary>
        AssetProtection,

        /// <summary> Asset Store Tools Packager。 </summary>
        AssetStoreToolsPackager,

        /// <summary> ログファイル。 </summary>
        Log,

        #endregion
    }
}
