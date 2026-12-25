using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace SymphonyFramework.SuiteModule
{
    /// <summary>
    ///     Suiteが必要とするシーン操作の最小契約。
    /// </summary>
    /// <remarks>
    ///     Scene Loadサブシステムの具象型からApplicationを切り離し、
    ///     実際のシーンロードを伴わない単体テストを可能にするために置く。
    /// </remarks>
    internal interface IBlockLoader
    {
        #region 外部向けAPI

        /// <summary>
        ///     指定したシーンが現在ロードされているか確認する。
        /// </summary>
        /// <param name="sceneName"> 確認するシーン名。 </param>
        /// <returns> ロード済みの場合はtrue。 </returns>
        bool IsSceneLoaded(string sceneName);

        /// <summary>
        ///     指定したシーンが、ロード後の初期化まで終わっているか確認する。
        /// </summary>
        /// <param name="sceneName"> 確認するシーン名。 </param>
        /// <returns> 使える状態の場合はtrue。初期化中とアンロード中はfalse。 </returns>
        bool IsSceneReady(string sceneName);

        /// <summary>
        ///     指定した複数シーンをまとめてロードする。
        /// </summary>
        /// <param name="requests"> ロードするシーン名と優先度の一覧。 </param>
        /// <param name="progress"> 平均進捗の通知先。 </param>
        /// <param name="token"> 処理を中断するトークン。 </param>
        /// <returns> すべてロードできた場合はtrue。 </returns>
        Task<bool> LoadScenesAsync(
            IReadOnlyList<SuiteSceneRequest> requests,
            IProgress<float> progress,
            CancellationToken token);

        /// <summary>
        ///     指定した複数シーンをまとめてアンロードする。
        /// </summary>
        /// <param name="sceneNames"> アンロードするシーン名の一覧。 </param>
        /// <param name="progress"> 平均進捗の通知先。 </param>
        /// <param name="token"> 処理を中断するトークン。 </param>
        /// <returns> すべてアンロードできた場合はtrue。 </returns>
        Task<bool> UnloadScenesAsync(
            IReadOnlyList<string> sceneNames,
            IProgress<float> progress,
            CancellationToken token);

        /// <summary>
        ///     指定した複数シーンを眠らせてロードし、完了状態へ進めずに止める。
        /// </summary>
        /// <param name="requests"> ロードするシーン名と優先度の一覧。すべて未ロードであること。 </param>
        /// <param name="progress"> 平均進捗の通知先。 </param>
        /// <returns> すべてロードできた場合はtrue。 </returns>
        /// <remarks> 一部が失敗しても、残りのロードの終了まで待つ。 </remarks>
        Task<bool> LoadHeldScenesAsync(
            IReadOnlyList<SuiteSceneRequest> requests,
            IProgress<float> progress);

        /// <summary>
        ///     止めておいた複数シーンを起こし、初期化まで進める。
        /// </summary>
        /// <param name="requests"> <see cref="LoadHeldScenesAsync" /> へ渡したシーン名と優先度。 </param>
        /// <returns> すべての初期化の完了までを表すTask。 </returns>
        Task FinishHeldScenesAsync(IReadOnlyList<SuiteSceneRequest> requests);

        /// <summary>
        ///     眠っているシーンを起こす。
        /// </summary>
        /// <param name="sceneName"> 起こすシーン名。眠っていない場合は何もしない。 </param>
        void WakeScene(string sceneName);

        #endregion
    }
}
