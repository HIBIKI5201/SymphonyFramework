using System;

using SymphonyFramework.SuiteModule;

namespace SymphonyFramework.AttaccaModule
{
    /// <summary>
    ///     シーンの切り替え1回分の、前後の対象と順序を表す。
    /// </summary>
    /// <remarks>
    ///     名前はイタリア語。フーガで、主題が終わる前に次の声部が入る手法を指す。
    ///     <see cref="Movimento" /> がシーン1つ、<see cref="SuiteAsset" /> がシーンの組、Stretto がその間のつなぎ方を表す。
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
            ValidateMovimento(from, nameof(from));
            ValidateMovimento(to, nameof(to));

            // シーン名で追跡するため、優先度だけが違う同じシーンも同時には持てない。
            if (string.Equals(from.SceneName, to.SceneName, StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    $"同じシーン {to.SceneName} へは切り替えられません。",
                    nameof(to));
            }

            ValidateOrder(order);

            HasFromSuite = false;
            HasToSuite = false;
            FromMovimento = from;
            ToMovimento = to;
            FromSuite = null;
            ToSuite = null;
            Order = order;
        }

        /// <summary>
        ///     前後のSuiteと順序を指定してStrettoを生成する。
        /// </summary>
        /// <param name="from"> アンロードするSuite。 </param>
        /// <param name="to"> ロードするSuite。 </param>
        /// <param name="order"> アンロードとロードの順序。 </param>
        /// <exception cref="ArgumentNullException"> どちらかのSuiteがnullの場合。 </exception>
        /// <exception cref="ArgumentException"> 前後が同じアセットの場合。 </exception>
        /// <exception cref="ArgumentOutOfRangeException"> orderが定義されていない値の場合。 </exception>
        public Stretto(
            SuiteAsset from,
            SuiteAsset to,
            CrossLoadOrderEnum order = CrossLoadOrderEnum.LoadFirst)
        {
            if (from == null) { throw new ArgumentNullException(nameof(from)); }

            if (to == null) { throw new ArgumentNullException(nameof(to)); }

            if (ReferenceEquals(from, to))
            {
                throw new ArgumentException(
                    $"同じSuite {to.SuiteName} へは切り替えられません。",
                    nameof(to));
            }

            ValidateOrder(order);

            HasFromSuite = true;
            HasToSuite = true;
            FromMovimento = default;
            ToMovimento = default;
            FromSuite = from;
            ToSuite = to;
            Order = order;
        }

        /// <summary>
        ///     シーンからSuiteへ切り替えるStrettoを生成する。
        /// </summary>
        /// <param name="from"> アンロードするシーン。優先度は使わない。 </param>
        /// <param name="to"> ロードするSuite。 </param>
        /// <param name="order"> アンロードとロードの順序。 </param>
        /// <exception cref="ArgumentNullException"> Suiteがnullの場合。 </exception>
        /// <exception cref="ArgumentException"> 未初期化のMovimentoを渡した場合。 </exception>
        /// <exception cref="ArgumentOutOfRangeException"> orderが定義されていない値の場合。 </exception>
        public Stretto(
            Movimento from,
            SuiteAsset to,
            CrossLoadOrderEnum order = CrossLoadOrderEnum.LoadFirst)
        {
            ValidateMovimento(from, nameof(from));
            if (to == null) { throw new ArgumentNullException(nameof(to)); }

            ValidateOrder(order);

            HasFromSuite = false;
            HasToSuite = true;
            FromMovimento = from;
            ToMovimento = default;
            FromSuite = null;
            ToSuite = to;
            Order = order;
        }

        /// <summary>
        ///     Suiteからシーンへ切り替えるStrettoを生成する。
        /// </summary>
        /// <param name="from"> アンロードするSuite。 </param>
        /// <param name="to"> ロードするシーンと優先度。 </param>
        /// <param name="order"> アンロードとロードの順序。 </param>
        /// <exception cref="ArgumentNullException"> Suiteがnullの場合。 </exception>
        /// <exception cref="ArgumentException"> 未初期化のMovimentoを渡した場合。 </exception>
        /// <exception cref="ArgumentOutOfRangeException"> orderが定義されていない値の場合。 </exception>
        public Stretto(
            SuiteAsset from,
            Movimento to,
            CrossLoadOrderEnum order = CrossLoadOrderEnum.LoadFirst)
        {
            if (from == null) { throw new ArgumentNullException(nameof(from)); }

            ValidateMovimento(to, nameof(to));

            ValidateOrder(order);

            HasFromSuite = true;
            HasToSuite = false;
            FromMovimento = default;
            ToMovimento = to;
            FromSuite = from;
            ToSuite = null;
            Order = order;
        }

        /// <summary> 前の対象をSuiteで指定したか。アセットが破棄された後も変わらない。 </summary>
        public bool HasFromSuite { get; }

        /// <summary> 次の対象をSuiteで指定したか。アセットが破棄された後も変わらない。 </summary>
        public bool HasToSuite { get; }

        /// <summary> アンロードするシーン。Suiteで指定した場合は既定値。 </summary>
        public Movimento FromMovimento { get; }

        /// <summary> ロードするシーンと優先度。Suiteで指定した場合は既定値。 </summary>
        public Movimento ToMovimento { get; }

        /// <summary> アンロードするSuite。シーンで指定した場合はnull。 </summary>
        public SuiteAsset FromSuite { get; }

        /// <summary> ロードするSuite。シーンで指定した場合はnull。 </summary>
        public SuiteAsset ToSuite { get; }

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
        /// <returns> 前後の対象と順序が一致する場合はtrue。 </returns>
        public bool Equals(Stretto other) =>
            HasFromSuite == other.HasFromSuite
            && HasToSuite == other.HasToSuite
            && FromMovimento.Equals(other.FromMovimento)
            && ToMovimento.Equals(other.ToMovimento)
            && ReferenceEquals(FromSuite, other.FromSuite)
            && ReferenceEquals(ToSuite, other.ToSuite)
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
        public override int GetHashCode() =>
            HashCode.Combine(FromMovimento, ToMovimento, FromSuite, ToSuite, (int)Order);

        #endregion

        #region 内部処理

        /// <summary>
        ///     Movimentoが対象のシーンを識別できるか検証する。
        /// </summary>
        /// <param name="movimento"> 検証するMovimento。 </param>
        /// <param name="parameterName"> 例外へ載せる引数名。 </param>
        private static void ValidateMovimento(Movimento movimento, string parameterName)
        {
            // コンストラクタを通らないMovimentoの既定値では、対象のシーンを識別できない。
            if (string.IsNullOrWhiteSpace(movimento.SceneName))
            {
                throw new ArgumentException("切り替えるシーンを指定してください。", parameterName);
            }
        }

        /// <summary>
        ///     定義されている順序か検証する。
        /// </summary>
        /// <param name="order"> 検証する順序。 </param>
        private static void ValidateOrder(CrossLoadOrderEnum order)
        {
            if (order < CrossLoadOrderEnum.LoadFirst || CrossLoadOrderEnum.Overlap < order)
            {
                throw new ArgumentOutOfRangeException(nameof(order), order, "定義されていない順序です。");
            }
        }

        #endregion
    }
}
