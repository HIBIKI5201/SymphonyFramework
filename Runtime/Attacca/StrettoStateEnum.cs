namespace SymphonyFramework.AttaccaModule
{
    /// <summary>
    ///     進行中のシーンの切り替えが、どの段階にあるかを表す。
    /// </summary>
    public enum StrettoStateEnum : int
    {
        #region 外部向けAPI

        /// <summary> 次のシーンを用意している状態。先に消す順序では、前のシーンのアンロードも含む。 </summary>
        Preparing = 0,

        /// <summary> 次のシーンの用意が済み、入れ替えの合図を待っている状態。 </summary>
        Ready = 1,

        /// <summary> 次のシーンへ入れ替え、初期化している状態。 </summary>
        Entering = 2,

        /// <summary> 次のシーンへ替わり、前のシーンのアンロードを待っている状態。 </summary>
        Entered = 3,

        /// <summary> 前のシーンをアンロードしている状態。 </summary>
        Completing = 4,

        /// <summary> 切り替えを取り消し、次のシーンを片付けている状態。 </summary>
        Canceling = 5

        #endregion
    }
}
