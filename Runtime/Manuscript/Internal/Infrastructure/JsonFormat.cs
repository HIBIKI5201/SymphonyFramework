namespace SymphonyFramework.ManuscriptModule
{
    /// <summary>
    ///     同梱ローダーが書き出すJSONの体裁を決める。
    /// </summary>
    internal static class JsonFormat
    {
        #region 外部向けAPI

        /// <summary> JSONを整形するかどうか。EditorとDevelopment Buildだけtrue。 </summary>
        /// <remarks> 復元は体裁に依存しないため、どちらで保存した値も互いに読める。 </remarks>
        internal static bool IsIndented =>
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            true;
#else
            false;
#endif

        #endregion
    }
}
