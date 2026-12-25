namespace SymphonyFramework.PartituraModule
{
    /// <summary>
    ///     ApplicationからUnity上のサービス所有処理を分離する境界。
    /// </summary>
    internal interface IHost
    {
        #region 外部向けAPI

        /// <summary>
        ///     Persistent登録されたComponentを所有階層へ接続する。
        /// </summary>
        /// <param name="instance"> 登録されたpayload。 </param>
        void Attach(object instance);

        /// <summary>
        ///     登録解除されたComponentを所有階層から切り離す。
        /// </summary>
        /// <param name="instance"> 登録解除されたpayload。 </param>
        void Detach(object instance);

        /// <summary>
        ///     IDisposableまたはComponentとしてpayloadを解放する。
        /// </summary>
        /// <param name="instance"> 解放するpayload。 </param>
        /// <returns> 解放処理を1つ以上実行した場合はtrue。 </returns>
        bool DisposeInstance(object instance);

        /// <summary>
        ///     payloadが利用可能か判定する。
        /// </summary>
        /// <param name="instance"> 判定するpayload。 </param>
        /// <returns> nullでも破棄済みのUnity Objectでもない場合はtrue。 </returns>
        bool IsAlive(object instance);

        #endregion
    }
}
