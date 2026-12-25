using System;
using System.Threading;

using UnityEngine;
using UnityEngine.SceneManagement;

namespace SymphonyFramework.AttaccaModule
{
    /// <remarks>
    ///     改名前の <see cref="LoadRequest" /> を受け取る転送。移行期間だけ残し、8.0.0 で削除する。
    ///     配列は暗黙に変換できず、名前付き引数 <c>request</c> の呼び出しも残るため、オーバーロードとして置く。
    /// </remarks>
    public static partial class Attacca
    {
        #region 外部向けAPI

        /// <summary> <see cref="LoadAsync(Movimento, IProgress{float}, LoadSceneMode, CancellationToken)" /> へ転送する。 </summary>
        [Obsolete("LoadRequest は Movimento へ改名しました。Movimento を使用してください。8.0.0 で削除します。")]
        public static Awaitable<bool> LoadAsync(
            LoadRequest request,
            IProgress<float> progress = null,
            LoadSceneMode mode = LoadSceneMode.Additive,
            CancellationToken token = default) =>
            LoadAsync((Movimento)request, progress, mode, token);

        /// <summary> <see cref="LoadAsync(Movimento[], IProgress{float}, CancellationToken)" /> へ転送する。 </summary>
        [Obsolete("LoadRequest は Movimento へ改名しました。Movimento を使用してください。8.0.0 で削除します。")]
        public static Awaitable<bool> LoadAsync(
            LoadRequest[] requests,
            IProgress<float> progress = null,
            CancellationToken token = default) =>
            LoadAsync(ToMovimenti(requests), progress, token);

        #endregion

        #region 内部処理

        /// <summary>
        ///     改名前の一覧を、順序を保って <see cref="Movimento" /> の一覧へ変換する。
        /// </summary>
        /// <param name="requests"> 変換する一覧。 </param>
        /// <returns> 変換した一覧。nullの場合はnull。 </returns>
        [Obsolete("LoadRequest の転送だけが使用します。")]
        private static Movimento[] ToMovimenti(LoadRequest[] requests) =>
            requests == null ? null : Array.ConvertAll(requests, request => (Movimento)request);

        #endregion
    }
}
