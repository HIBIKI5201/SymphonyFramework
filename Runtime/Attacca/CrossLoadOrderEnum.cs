namespace SymphonyFramework.AttaccaModule
{
    /// <summary>
    ///     シーンを切り替えるとき、前のシーンのアンロードと次のシーンのロードをどの順で行うかを表す。
    /// </summary>
    public enum CrossLoadOrderEnum : int
    {
        #region 外部向けAPI

        /// <summary> 次のシーンを眠らせてロードし、入れ替えてから前のシーンをアンロードする。 </summary>
        LoadFirst = 0,

        /// <summary> 前のシーンをアンロードしてから、次のシーンをロードする。 </summary>
        UnloadFirst = 1,

        /// <summary> 前のシーンを眠らせ、アンロードと次のシーンのロードを同時に始める。 </summary>
        Parallel = 2,

        /// <summary> 前のシーンを動かしたまま次のシーンもロードして動かし、その後で前のシーンをアンロードする。 </summary>
        Overlap = 3

        #endregion
    }
}
