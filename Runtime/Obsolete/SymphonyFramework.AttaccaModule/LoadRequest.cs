using System;

namespace SymphonyFramework.AttaccaModule
{
    /// <summary>
    ///     7.9 までの <c>LoadRequest</c>。<see cref="Movimento" /> へ改名した。
    /// </summary>
    /// <remarks> 移行期間だけ残し、8.0.0 で削除する。<see cref="Movimento" /> へ暗黙に変換できる。 </remarks>
    [Obsolete("LoadRequest は Movimento へ改名しました。Movimento を使用してください。8.0.0 で削除します。")]
    public readonly struct LoadRequest : IEquatable<LoadRequest>
    {
        #region 外部向けAPI

        /// <summary>
        ///     ロード対象と優先度を指定して生成する。
        /// </summary>
        /// <param name="sceneName"> ロードするシーン名。 </param>
        /// <param name="priority"> Active Scene選択に使用する優先度。 </param>
        /// <exception cref="ArgumentException"> シーン名がnull、空、空白の場合。 </exception>
        public LoadRequest(string sceneName, int priority = 0)
        {
            _movimento = new Movimento(sceneName, priority);
        }

        /// <summary> ロードするシーン名。 </summary>
        public string SceneName => _movimento.SceneName;

        /// <summary> Active Scene選択に使用する優先度。 </summary>
        public int Priority => _movimento.Priority;

        /// <summary> 同じ値を持つ <see cref="Movimento" /> へ変換する。 </summary>
        public static implicit operator Movimento(LoadRequest request) => request._movimento;

        /// <summary> 2つの値が等しいか判定する。 </summary>
        public static bool operator ==(LoadRequest left, LoadRequest right) => left.Equals(right);

        /// <summary> 2つの値が異なるか判定する。 </summary>
        public static bool operator !=(LoadRequest left, LoadRequest right) => !left.Equals(right);

        /// <inheritdoc />
        public bool Equals(LoadRequest other) => _movimento.Equals(other._movimento);

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is LoadRequest other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => _movimento.GetHashCode();

        #endregion

        #region 内部処理

        private readonly Movimento _movimento;

        #endregion
    }
}
