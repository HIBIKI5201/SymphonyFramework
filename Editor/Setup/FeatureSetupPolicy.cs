namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     新規導入か既存プロジェクトの更新かを判定する。
    /// </summary>
    /// <remarks>
    ///     Unity APIへ触れない判定だけを持ち、ファイルの有無の確認は呼び出し側が行う。
    /// </remarks>
    internal static class FeatureSetupPolicy
    {
        #region 外部向けAPI

        /// <summary>
        ///     機能設定アセットの初期状態を判定する。
        /// </summary>
        /// <param name="hasFeatureConfig"> 機能設定アセットが既にある場合はtrue。 </param>
        /// <param name="hasAnyLegacyConfig">
        ///     機能設定より前から存在するRuntime設定アセット（SceneLoadConfigなど）が1つでもある場合はtrue。
        /// </param>
        /// <returns> 判定結果。 </returns>
        internal static FeatureSetupDecisionEnum Decide(bool hasFeatureConfig, bool hasAnyLegacyConfig)
        {
            // 一度作った機能設定は利用者の選択なので、以後は判定し直さない。
            if (hasFeatureConfig) { return FeatureSetupDecisionEnum.AlreadyDecided; }

            // 旧来の設定があるなら、機能設定を導入する前から全機能が動いていたプロジェクトである。
            return hasAnyLegacyConfig
                ? FeatureSetupDecisionEnum.Upgrade
                : FeatureSetupDecisionEnum.FreshInstall;
        }

        #endregion
    }
}
