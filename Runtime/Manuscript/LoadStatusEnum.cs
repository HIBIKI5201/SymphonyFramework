namespace SymphonyFramework.ManuscriptModule
{
    /// <summary>
    ///     セーブデータの読み込みが、どの経路で完了したかを表す。
    /// </summary>
    public enum LoadStatusEnum
    {
        #region 外部向けAPI

        /// <summary> 保存値をそのまま復元した。 </summary>
        Loaded,

        /// <summary> 保存値が無いため、既定値を作った。 </summary>
        CreatedDefault,

        /// <summary> 本体が無いか壊れていたため、控えから復元した。 </summary>
        RecoveredFromBackup,

        /// <summary> 本体も控えも復元できなかったため、既定値を作った。 </summary>
        Corrupted

        #endregion
    }
}
