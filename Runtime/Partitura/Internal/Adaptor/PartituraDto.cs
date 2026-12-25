namespace SymphonyFramework.PartituraModule
{
    /// <summary>
    ///     QueryからViewへ渡す、登録1件分の更新値。
    /// </summary>
    /// <remarks> 受け渡しの間だけ使う。保持する側は、必要な値を自身の型へ写す。 </remarks>
    internal readonly ref struct PartituraDto
    {
        #region 外部向けAPI

        /// <summary>
        ///     表示に必要な値を指定して更新値を生成する。
        /// </summary>
        /// <param name="serviceTypeName"> 登録キーの短い型名。 </param>
        /// <param name="instanceName"> 登録payloadの表示名。 </param>
        /// <param name="lifetime"> 登録時に指定された登録方式。 </param>
        internal PartituraDto(
            string serviceTypeName,
            string instanceName,
            LifetimeEnum lifetime)
        {
            ServiceTypeName = serviceTypeName;
            InstanceName = instanceName;
            Lifetime = lifetime;
        }

        /// <summary> 登録キーの短い型名。 </summary>
        internal string ServiceTypeName { get; }

        /// <summary> 登録payloadの表示名。 </summary>
        internal string InstanceName { get; }

        /// <summary> 登録時に指定された登録方式。 </summary>
        internal LifetimeEnum Lifetime { get; }

        #endregion
    }

    /// <summary>
    ///     登録1件分の更新値を受け取る処理。
    /// </summary>
    /// <param name="dto"> 受け取る更新値。 </param>
    internal delegate void PartituraDtoHandler(in PartituraDto dto);
}
