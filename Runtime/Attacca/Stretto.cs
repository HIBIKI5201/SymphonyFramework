using System;

namespace SymphonyFramework.AttaccaModule
{
    /// <summary>
    ///     シーンの切り替え1回分の、前後のシーンと順序を表す。
    /// </summary>
    /// <remarks>
    ///     名前はイタリア語。フーガで、主題が終わる前に次の声部が入る手法を指す。
    ///     <see cref="Movimento" /> がシーン1つ、Stretto がその間のつなぎ方を表す。
    /// </remarks>
    public readonly struct Stretto : IEquatable<Stretto>
    {
        #region 外部向けAPI

        /// <summary>
        ///     前後のシーンと順序を指定してStrettoを生成する。
        /// </summary>
        /// <param name="from"> アンロードするシーン。優先度は使わない。 </param>
        /// <param name="to"> ロードするシーンと優先度。 </param>
        /// <param name="order"> アンロードとロードの順序。 </param>
        /// <exception cref="ArgumentException"> 未初期化のMovimentoを渡した場合、または前後が同じシーンの場合。 </exception>
        /// <exception cref="ArgumentOutOfRangeException"> orderが定義されていない値の場合。 </exception>
        public Stretto(
            Movimento from,
            Movimento to,
            CrossLoadOrderEnum order = CrossLoadOrderEnum.LoadFirst)
        {
            // コンストラクタを通らないMovimentoの既定値では、対象のシーンを識別できない。
            if (string.IsNullOrWhiteSpace(from.SceneName))
            {
                throw new ArgumentException("アンロードするシーンを指定してください。", nameof(from));
            }

            if (string.IsNullOrWhiteSpace(to.SceneName))
            {
                throw new ArgumentException("ロードするシーンを指定してください。", nameof(to));
            }

            // シーン名で追跡するため、優先度だけが違う同じシーンも同時には持てない。
            if (string.Equals(from.SceneName, to.SceneName, StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    $"同じシーン {to.SceneName} へは切り替えられません。",
                    nameof(to));
            }

            if (order < CrossLoadOrderEnum.LoadFirst || CrossLoadOrderEnum.Overlap < order)
            {
                throw new ArgumentOutOfRangeException(nameof(order), order, "定義されていない順序です。");
            }

            FromMovimento = from;
            ToMovimento = to;
            Order = order;
        }

        /// <summary> アンロードするシーン。 </summary>
        public Movimento FromMovimento { get; }

        /// <summary> ロードするシーンと優先度。 </summary>
        public Movimento ToMovimento { get; }

        /// <summary> アンロードとロードの順序。 </summary>
        public CrossLoadOrderEnum Order { get; }

        /// <summary>
        ///     2つのStrettoが同じ内容を持つか判定する。
        /// </summary>
        /// <param name="left"> 左辺のStretto。 </param>
        /// <param name="right"> 右辺のStretto。 </param>
        /// <returns> 同値の場合はtrue。 </returns>
        public static bool operator ==(Stretto left, Stretto right) => left.Equals(right);

        /// <summary>
        ///     2つのStrettoが異なる内容を持つか判定する。
        /// </summary>
        /// <param name="left"> 左辺のStretto。 </param>
        /// <param name="right"> 右辺のStretto。 </param>
        /// <returns> 異なる場合はtrue。 </returns>
        public static bool operator !=(Stretto left, Stretto right) => !left.Equals(right);

        /// <summary>
        ///     指定したStrettoと同値か判定する。
        /// </summary>
        /// <param name="other"> 比較対象。 </param>
        /// <returns> 前後のMovimentoと順序が一致する場合はtrue。 </returns>
        public bool Equals(Stretto other) =>
            FromMovimento.Equals(other.FromMovimento)
            && ToMovimento.Equals(other.ToMovimento)
            && Order == other.Order;

        /// <summary>
        ///     指定したオブジェクトと同値か判定する。
        /// </summary>
        /// <param name="obj"> 比較対象。 </param>
        /// <returns> 同値のStrettoの場合はtrue。 </returns>
        public override bool Equals(object obj) => obj is Stretto other && Equals(other);

        /// <summary>
        ///     前後のシーンと順序に基づくハッシュコードを返す。
        /// </summary>
        /// <returns> ハッシュコード。 </returns>
        public override int GetHashCode() => HashCode.Combine(FromMovimento, ToMovimento, (int)Order);

        #endregion
    }
}
