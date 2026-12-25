using System;
using System.Collections.Generic;
using System.Threading;

using SymphonyFramework.AttaccaModule;

using UnityEngine;

namespace SymphonyFramework.SuiteModule
{
    /// <summary>
    ///     7.9 までの <c>Suite</c> を <see cref="Attacca" /> へ転送する。
    /// </summary>
    /// <remarks>
    ///     Suiteの操作はAttaccaへ統合した（7.10.0）。移行期間だけ残し、8.0.0 で削除する。
    ///     <see cref="SuiteAsset" /> などの型は非推奨ではない。
    /// </remarks>
    [Obsolete("Suite の操作は Attacca へ統合しました。Attacca.LoadAsync(SuiteAsset) などを使用してください。8.0.0 で削除します。")]
    public static class Suite
    {
        #region 外部向けAPI

        /// <summary> <see cref="Attacca.LoadAsync(SuiteAsset, IProgress{float}, CancellationToken)" /> へ転送する。 </summary>
        public static Awaitable<bool> LoadAsync(
            SuiteAsset block,
            IProgress<float> progress = null,
            CancellationToken token = default) =>
            Attacca.LoadAsync(block, progress, token);

        /// <summary> <see cref="Attacca.UnloadAsync(SuiteAsset, IProgress{float}, CancellationToken)" /> へ転送する。 </summary>
        public static Awaitable<bool> UnloadAsync(
            SuiteAsset block,
            IProgress<float> progress = null,
            CancellationToken token = default) =>
            Attacca.UnloadAsync(block, progress, token);

        /// <summary> Suite名が追跡中か確認する。<see cref="Attacca.TryGetSuiteInfo(string, out SuiteInfo)" /> へ転送する。 </summary>
        public static bool IsLoaded(string suiteName) => Attacca.TryGetSuiteInfo(suiteName, out _);

        /// <summary> <see cref="Attacca.TryGetSuiteInfo(string, out SuiteInfo)" /> へ転送する。 </summary>
        public static bool TryGetInfo(string suiteName, out SuiteInfo suiteInfo) =>
            Attacca.TryGetSuiteInfo(suiteName, out suiteInfo);

        /// <summary> <see cref="Attacca.GetSuiteInfos" /> へ転送する。 </summary>
        public static IReadOnlyList<SuiteInfo> GetInfos() => Attacca.GetSuiteInfos();

        #endregion
    }
}
