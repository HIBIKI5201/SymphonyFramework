using System;

namespace SymphonyFramework.PartituraModule
{
    /// <summary>
    ///     一覧へ表示する登録1件分の値。
    /// </summary>
    internal readonly struct PartituraViewItem : IEquatable<PartituraViewItem>
    {
        #region 外部向けAPI

        /// <summary>
        ///     更新値から表示する値を写し取る。
        /// </summary>
        /// <param name="dto"> 写し取る更新値。 </param>
        internal PartituraViewItem(in PartituraDto dto)
        {
            ServiceTypeName = dto.ServiceTypeName;
            InstanceName = dto.InstanceName;
            Lifetime = dto.Lifetime;
        }

        /// <summary> 登録キーの短い型名。 </summary>
        internal string ServiceTypeName { get; }

        /// <summary> 登録payloadの表示名。 </summary>
        internal string InstanceName { get; }

        /// <summary> 登録時に指定された登録方式。 </summary>
        internal LifetimeEnum Lifetime { get; }

        /// <summary>
        ///     指定した値と同値か判定する。
        /// </summary>
        /// <param name="other"> 比較対象。 </param>
        /// <returns> すべての値が一致する場合はtrue。 </returns>
        public bool Equals(PartituraViewItem other) =>
            string.Equals(ServiceTypeName, other.ServiceTypeName, StringComparison.Ordinal)
            && string.Equals(InstanceName, other.InstanceName, StringComparison.Ordinal)
            && Lifetime == other.Lifetime;

        /// <summary>
        ///     指定したオブジェクトと同値か判定する。
        /// </summary>
        /// <param name="obj"> 比較対象。 </param>
        /// <returns> 同値のPartituraViewItemの場合はtrue。 </returns>
        public override bool Equals(object obj) =>
            obj is PartituraViewItem other && Equals(other);

        /// <summary>
        ///     全値に基づくハッシュコードを返す。
        /// </summary>
        /// <returns> ハッシュコード。 </returns>
        public override int GetHashCode() =>
            HashCode.Combine(ServiceTypeName, InstanceName, Lifetime);

        #endregion
    }
}
