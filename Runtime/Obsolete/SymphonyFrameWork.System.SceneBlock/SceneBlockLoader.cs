using System.Collections.Generic;
using System.Threading;

using SymphonyFramework.AttaccaModule;
using SymphonyFramework.SuiteModule;

using UnityEngine;

namespace SymphonyFrameWork.System.SceneBlock
{
    /// <summary>
    ///     6.x の <c>SceneBlockLoader</c> を <see cref="Attacca" /> へ転送する。
    /// </summary>
    /// <remarks>
    ///     7.0.0 の移行期間だけ残す。8.0.0 で削除する。
    ///     引数と戻り値は新しい型（<see cref="SuiteAsset" />、<see cref="SuiteInfo" />）になる。
    ///     旧型名（<c>SceneBlockAsset</c>、<c>SceneBlockInfo</c>）は、新しい型の <c>[MovedFrom]</c> で Unity の API Updater が書き換える。
    /// </remarks>
    [global::System.Obsolete("SceneBlockLoader は Attacca（名前空間 SymphonyFramework.AttaccaModule）へ統合しました。Attacca.LoadAsync(SuiteAsset) などを使用してください。8.0.0 で削除します。")]
    public static class SceneBlockLoader
    {
        #region 外部向けAPI

        /// <summary> <see cref="Attacca.LoadAsync(SuiteAsset, global::System.IProgress{float}, CancellationToken)" /> へ転送する。 </summary>
        public static Awaitable<bool> LoadAsync(
            SuiteAsset block,
            global::System.IProgress<float> progress = null,
            CancellationToken token = default) =>
            Attacca.LoadAsync(block, progress, token);

        /// <summary> <see cref="Attacca.UnloadAsync(SuiteAsset, global::System.IProgress{float}, CancellationToken)" /> へ転送する。 </summary>
        public static Awaitable<bool> UnloadAsync(
            SuiteAsset block,
            global::System.IProgress<float> progress = null,
            CancellationToken token = default) =>
            Attacca.UnloadAsync(block, progress, token);

        /// <summary> <see cref="Attacca.TryGetSuiteInfo(string, out SuiteInfo)" /> へ転送する。 </summary>
        public static bool IsLoaded(string blockName) => Attacca.TryGetSuiteInfo(blockName, out _);

        /// <summary> 旧 <c>TryGetBlockInfo</c>。<see cref="Attacca.TryGetSuiteInfo(string, out SuiteInfo)" /> へ転送する。 </summary>
        public static bool TryGetBlockInfo(string blockName, out SuiteInfo blockInfo) =>
            Attacca.TryGetSuiteInfo(blockName, out blockInfo);

        /// <summary> 旧 <c>GetBlockInfos</c>。<see cref="Attacca.GetSuiteInfos" /> へ転送する。 </summary>
        public static IReadOnlyList<SuiteInfo> GetBlockInfos() => Attacca.GetSuiteInfos();

        #endregion
    }
}
