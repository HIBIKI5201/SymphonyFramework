namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Symphony Administratorのパネルを分けるカテゴリー。
    /// </summary>
    internal enum AdministratorCategoryEnum
    {
        #region 外部向けAPI

        /// <summary> Play Mode中のモジュールの状態。 </summary>
        Runtime,

        /// <summary> どのRuntimeモジュールにも属さないEditor機能の状態と操作。 </summary>
        Editor,

        #endregion
    }
}
