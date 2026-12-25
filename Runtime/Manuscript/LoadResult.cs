namespace SymphonyFramework.ManuscriptModule
{
    /// <summary>
    ///     読み込んだセーブデータと、読み込みの経路を一組で表す。
    /// </summary>
    /// <typeparam name="T"> セーブデータの型。 </typeparam>
    public readonly struct LoadResult<T> where T : Content
    {
        #region 外部向けAPI

        /// <summary>
        ///     読み込んだ内容と経路を指定して生成する。
        /// </summary>
        /// <param name="data"> 読み込んだセーブデータ。 </param>
        /// <param name="status"> 読み込みの経路。 </param>
        internal LoadResult(T data, LoadStatusEnum status)
        {
            // 同じ読み込みで確定した内容と経路を、後から変わらない一組として公開する。
            Data = data;
            Status = status;
        }

        /// <summary> 読み込んだセーブデータ。どの経路でもnullにならない。 </summary>
        public T Data { get; }

        /// <summary> 読み込みの経路。 </summary>
        public LoadStatusEnum Status { get; }

        #endregion
    }
}
