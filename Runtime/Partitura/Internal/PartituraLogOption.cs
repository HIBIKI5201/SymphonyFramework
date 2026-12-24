namespace SymphonyFramework.PartituraModule
{
    /// <summary>
    ///     Partituraの開発環境向けログ出力可否を保持する。
    /// </summary>
    internal static class PartituraLogOption
    {
        #region 外部向けAPI

        /// <summary> インスタンス登録ログを出力するか。 </summary>
        internal static bool IsSetInstanceLogEnabled { get; set; } = true;

        /// <summary> インスタンス取得ログを出力するか。 </summary>
        internal static bool IsGetInstanceLogEnabled { get; set; }

        /// <summary> インスタンス破棄ログを出力するか。 </summary>
        internal static bool IsDestroyInstanceLogEnabled { get; set; } = true;

        #endregion
    }
}
