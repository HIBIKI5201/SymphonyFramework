namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     機能設定アセットが無いときに、どの初期状態で作るかの判定結果。
    /// </summary>
    internal enum FeatureSetupDecisionEnum
    {
        #region 外部向けAPI

        /// <summary> 機能設定アセットが既にあり、何もしない。 </summary>
        AlreadyDecided,

        /// <summary> 新規導入。全機能を無効にし、セットアップウィンドウを表示する。 </summary>
        FreshInstall,

        /// <summary> 既存プロジェクトの更新。全機能を有効にし、挙動を変えない。 </summary>
        Upgrade,

        #endregion
    }
}
