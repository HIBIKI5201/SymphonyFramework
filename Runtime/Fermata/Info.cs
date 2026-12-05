using System;
using UnityEngine.Scripting.APIUpdating;

namespace SymphonyFramework.FermataModule
{
    /// <summary>
    ///     ポーズ機構の管理状態を取得時点の不変値として表す。
    /// </summary>
    // 6.x の名前（SymphonyFrameWork.System）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.System",
        sourceAssembly: "SymphonyFrameWork",
        sourceClassName: "PauseInfo")]
    public readonly struct Info : IEquatable<Info>
    {
        #region 外部向けAPI

        /// <summary>
        ///     ポーズ状態と購読件数から情報を生成する。
        /// </summary>
        /// <remarks> <see cref="FermataQuery"/>が生成し、利用側は<see cref="Fermata.GetPauseInfo"/>で取得する。 </remarks>
        /// <param name="isPaused"> 現在ポーズ中かどうか。 </param>
        /// <param name="pausableSubscriberCount"> ポーズ通知を購読している対象の件数。 </param>
        /// <param name="category"> 対象のカテゴリー。全体を表す場合はnull。 </param>
        internal Info(bool isPaused, int pausableSubscriberCount, Type category = null)
        {
            IsPaused = isPaused;
            PausableSubscriberCount = pausableSubscriberCount;
            Category = category;
        }

        /// <summary> 現在ポーズ中かどうか。 </summary>
        /// <remarks>
        ///     <see cref="Category"/>がnullの場合は「どれか1つでもポーズ中か」を表す。
        /// </remarks>
        public bool IsPaused { get; }

        /// <summary> <see cref="IPausable"/>としてポーズ通知を購読している対象の件数。 </summary>
        /// <remarks>
        ///     解除し忘れが積み上がっていないかの確認に使う。
        ///     <see cref="Category"/>を指定した場合はそのカテゴリーに属する対象の件数になる。
        /// </remarks>
        public int PausableSubscriberCount { get; }

        /// <summary> この情報が表すカテゴリー。全体を表す場合はnull。 </summary>
        /// <remarks>
        ///     <see cref="Fermata.GetPauseInfo{TCategory}"/>で取得した場合に、
        ///     どのカテゴリーの情報かを見分けるために持つ。
        /// </remarks>
        public Type Category { get; }

        /// <summary>
        ///     管理状態が等しいか判定する。
        /// </summary>
        /// <param name="other"> 比較対象。 </param>
        /// <returns> ポーズ状態、購読件数、カテゴリーがいずれも等しい場合はtrue。 </returns>
        public bool Equals(Info other) =>
            IsPaused == other.IsPaused
            && PausableSubscriberCount == other.PausableSubscriberCount
            && Category == other.Category;

        /// <summary>
        ///     管理状態が等しいか判定する。
        /// </summary>
        /// <param name="obj"> 比較対象。 </param>
        /// <returns> 同じ型で管理状態が等しい場合はtrue。 </returns>
        public override bool Equals(object obj) => obj is Info other && Equals(other);

        /// <summary>
        ///     管理状態に基づくハッシュコードを返す。
        /// </summary>
        /// <returns> ハッシュコード。 </returns>
        public override int GetHashCode()
        {
            unchecked
            {
                int hashCode = (IsPaused.GetHashCode() * 397) ^ PausableSubscriberCount;

                // カテゴリーは参照比較で等価判定するため、既定のハッシュをそのまま混ぜる。
                return (hashCode * 397) ^ (Category != null ? Category.GetHashCode() : 0);
            }
        }

        /// <summary>
        ///     2つの管理状態が等しいか判定する。
        /// </summary>
        /// <param name="left"> 左辺。 </param>
        /// <param name="right"> 右辺。 </param>
        /// <returns> 等しい場合はtrue。 </returns>
        public static bool operator ==(Info left, Info right) => left.Equals(right);

        /// <summary>
        ///     2つの管理状態が異なるか判定する。
        /// </summary>
        /// <param name="left"> 左辺。 </param>
        /// <param name="right"> 右辺。 </param>
        /// <returns> 異なる場合はtrue。 </returns>
        public static bool operator !=(Info left, Info right) => !left.Equals(right);

        #endregion
    }
}
