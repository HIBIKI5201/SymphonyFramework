namespace SymphonyFramework.Config
{
    /// <summary>
    ///     セットアップで有効・無効を切り替えるRuntimeモジュール。
    /// </summary>
    internal enum FeatureKindEnum
    {
        #region 外部向けAPI

        /// <summary> セーブデータ管理（Manuscript）。 </summary>
        Manuscript,

        /// <summary> ポーズ管理（Fermata）。 </summary>
        Fermata,

        /// <summary> サービス共有（Partitura）。 </summary>
        Partitura,

        /// <summary> シーン遷移（Attacca）。 </summary>
        Attacca,

        /// <summary> シーンブロック（Suite）。Attaccaを必要とする。 </summary>
        Suite,

        /// <summary> オーディオ（Sonority）。 </summary>
        Sonority,

        /// <summary> デバッグ用HUD。 </summary>
        DebugHUD,

        #endregion
    }
}
