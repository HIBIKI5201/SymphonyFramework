using System;

namespace SymphonyFramework.SonorityModule
{
    /// <summary>
    ///     再生を始めた1つの音を、後から止めるために識別する。
    /// </summary>
    /// <remarks>
    ///     番号は再利用しないため、再生が終わった音のハンドルが別の音を指すことはない。
    ///     <c>default</c>は、どの音も指さない無効なハンドルを表す。
    /// </remarks>
    public readonly struct SoundHandle : IEquatable<SoundHandle>
    {
        #region 外部向けAPI

        /// <summary>
        ///     再生ごとの番号を指定して生成する。
        /// </summary>
        /// <param name="id"> 1以上の番号。 </param>
        internal SoundHandle(long id)
        {
            Id = id;
        }

        /// <summary> 再生ごとの番号。無効なハンドルでは0。 </summary>
        public long Id { get; }

        /// <summary> 再生を始めた音を指すかどうか。再生中かどうかは表さない。 </summary>
        public bool IsValid => Id > 0;

        /// <summary>
        ///     同じ再生を指すか判定する。
        /// </summary>
        /// <param name="other"> 比較するハンドル。 </param>
        /// <returns> 同じ再生を指す場合はtrue。 </returns>
        public bool Equals(SoundHandle other) => Id == other.Id;

        /// <summary>
        ///     同じ再生を指すか判定する。
        /// </summary>
        /// <param name="obj"> 比較する値。 </param>
        /// <returns> 同じ再生を指すハンドルの場合はtrue。 </returns>
        public override bool Equals(object obj) => obj is SoundHandle other && Equals(other);

        /// <summary>
        ///     番号に基づくハッシュコードを返す。
        /// </summary>
        /// <returns> ハッシュコード。 </returns>
        public override int GetHashCode() => Id.GetHashCode();

        /// <summary>
        ///     同じ再生を指すか判定する。
        /// </summary>
        /// <param name="left"> 左辺のハンドル。 </param>
        /// <param name="right"> 右辺のハンドル。 </param>
        /// <returns> 同じ再生を指す場合はtrue。 </returns>
        public static bool operator ==(SoundHandle left, SoundHandle right) => left.Equals(right);

        /// <summary>
        ///     異なる再生を指すか判定する。
        /// </summary>
        /// <param name="left"> 左辺のハンドル。 </param>
        /// <param name="right"> 右辺のハンドル。 </param>
        /// <returns> 異なる再生を指す場合はtrue。 </returns>
        public static bool operator !=(SoundHandle left, SoundHandle right) => !left.Equals(right);

        #endregion
    }
}
