using System;
using System.Collections.Generic;

namespace SymphonyFramework.AttaccaModule
{
    /// <summary>
    ///     進行中のシーンの切り替えの状態を表す不変なスナップショット。
    /// </summary>
    public readonly struct StrettoInfo : IEquatable<StrettoInfo>
    {
        #region 外部向けAPI

        /// <summary>
        ///     Queryが抽出した状態からスナップショットを生成する。
        /// </summary>
        /// <param name="state"> 切り替えの段階。 </param>
        /// <param name="progress"> 0から1の範囲に正規化された、次のシーンのロード進捗。 </param>
        /// <param name="order"> アンロードとロードの順序。 </param>
        /// <param name="fromSceneNames"> 前のシーン名。変更されない一覧であること。 </param>
        /// <param name="toSceneNames"> 次のシーン名。変更されない一覧であること。 </param>
        internal StrettoInfo(
            StrettoStateEnum state,
            float progress,
            CrossLoadOrderEnum order,
            IReadOnlyList<string> fromSceneNames,
            IReadOnlyList<string> toSceneNames)
        {
            State = state;
            Progress = progress;
            Order = order;
            _fromSceneNames = fromSceneNames;
            _toSceneNames = toSceneNames;
        }

        /// <summary> 切り替えの段階。 </summary>
        public StrettoStateEnum State { get; }

        /// <summary> 0から1の範囲に正規化された、次のシーンのロード進捗。 </summary>
        public float Progress { get; }

        /// <summary> アンロードとロードの順序。 </summary>
        public CrossLoadOrderEnum Order { get; }

        /// <summary> 前のシーン名。Suiteから切り替える場合は、そのSuiteの全シーン。追跡していないSuiteでは空。 </summary>
        public IReadOnlyList<string> FromSceneNames => _fromSceneNames ?? Array.Empty<string>();

        /// <summary> 次のシーン名。Suiteへ切り替える場合は、そのSuiteの全シーン。 </summary>
        public IReadOnlyList<string> ToSceneNames => _toSceneNames ?? Array.Empty<string>();

        /// <summary>
        ///     2つのスナップショットが同じ値を持つか判定する。
        /// </summary>
        /// <param name="left"> 左辺のスナップショット。 </param>
        /// <param name="right"> 右辺のスナップショット。 </param>
        /// <returns> 同値の場合はtrue。 </returns>
        public static bool operator ==(StrettoInfo left, StrettoInfo right) => left.Equals(right);

        /// <summary>
        ///     2つのスナップショットが異なる値を持つか判定する。
        /// </summary>
        /// <param name="left"> 左辺のスナップショット。 </param>
        /// <param name="right"> 右辺のスナップショット。 </param>
        /// <returns> 異なる場合はtrue。 </returns>
        public static bool operator !=(StrettoInfo left, StrettoInfo right) => !left.Equals(right);

        /// <summary>
        ///     指定したスナップショットと同値か判定する。
        /// </summary>
        /// <param name="other"> 比較対象。 </param>
        /// <returns> シーン名の並びを含め、すべての値が一致する場合はtrue。 </returns>
        public bool Equals(StrettoInfo other) =>
            State == other.State
            && Progress.Equals(other.Progress)
            && Order == other.Order
            && HasSameNames(FromSceneNames, other.FromSceneNames)
            && HasSameNames(ToSceneNames, other.ToSceneNames);

        /// <summary>
        ///     指定したオブジェクトと同値か判定する。
        /// </summary>
        /// <param name="obj"> 比較対象。 </param>
        /// <returns> 同値のStrettoInfoの場合はtrue。 </returns>
        public override bool Equals(object obj) => obj is StrettoInfo other && Equals(other);

        /// <summary>
        ///     スナップショットの値に基づくハッシュコードを返す。
        /// </summary>
        /// <returns> ハッシュコード。 </returns>
        public override int GetHashCode()
        {
            HashCode hashCode = new();
            hashCode.Add((int)State);
            hashCode.Add(Progress);
            hashCode.Add((int)Order);
            foreach (string sceneName in FromSceneNames) { hashCode.Add(sceneName, StringComparer.Ordinal); }

            foreach (string sceneName in ToSceneNames) { hashCode.Add(sceneName, StringComparer.Ordinal); }

            return hashCode.ToHashCode();
        }

        #endregion

        #region 内部処理

        private readonly IReadOnlyList<string> _fromSceneNames;
        private readonly IReadOnlyList<string> _toSceneNames;

        /// <summary>
        ///     2つのシーン名の一覧が、並びも含めて一致するか判定する。
        /// </summary>
        /// <param name="left"> 左辺の一覧。 </param>
        /// <param name="right"> 右辺の一覧。 </param>
        /// <returns> 一致する場合はtrue。 </returns>
        private static bool HasSameNames(IReadOnlyList<string> left, IReadOnlyList<string> right)
        {
            if (ReferenceEquals(left, right)) { return true; }

            if (left.Count != right.Count) { return false; }

            for (int i = 0; i < left.Count; i++)
            {
                if (!string.Equals(left[i], right[i], StringComparison.Ordinal)) { return false; }
            }

            return true;
        }

        #endregion
    }
}
