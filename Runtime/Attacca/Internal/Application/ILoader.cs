using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using UnityEngine.SceneManagement;

namespace SymphonyFramework.AttaccaModule
{
    /// <summary>
    ///     ApplicationからUnityのScene操作を利用するための最小契約。
    /// </summary>
    internal interface ILoader
    {
        #region 外部向けAPI

        /// <summary> Unityが現在選択しているActive Scene名。 </summary>
        string ActiveSceneName { get; }

        /// <summary>
        ///     Unityで現在ロード済みのシーン名一覧を返す。
        /// </summary>
        /// <returns> ロード済みシーン名のスナップショット。 </returns>
        IReadOnlyList<string> GetLoadedSceneNames();

        /// <summary>
        ///     指定したロード済みSceneを取得する。
        /// </summary>
        /// <param name="sceneName"> シーン名。 </param>
        /// <param name="scene"> 取得できたScene。 </param>
        /// <returns> 有効なロード済みSceneを取得できた場合はtrue。 </returns>
        bool TryGetLoadedScene(string sceneName, out Scene scene);

        /// <summary>
        ///     指定したロード済みSceneをActive Sceneにする。
        /// </summary>
        /// <param name="sceneName"> シーン名。 </param>
        /// <returns> 切り替えられた場合はtrue。 </returns>
        bool TrySetActiveScene(string sceneName);

        /// <summary>
        ///     指定したSceneをAdditiveでロードする。
        /// </summary>
        /// <param name="sceneName"> シーン名。 </param>
        /// <param name="isDormant"> trueの場合、Startより前にルートObjectを眠らせる。 </param>
        /// <param name="progress"> 進捗の通知先。 </param>
        /// <param name="token"> 待機を中断するトークン。 </param>
        /// <returns> ロードに成功した場合はtrue。 </returns>
        Task<bool> LoadSceneAsync(
            string sceneName,
            bool isDormant,
            IProgress<float> progress,
            CancellationToken token);

        /// <summary>
        ///     指定したSceneをアンロードする。
        /// </summary>
        /// <param name="sceneName"> シーン名。 </param>
        /// <param name="progress"> 進捗の通知先。 </param>
        /// <param name="token"> 待機を中断するトークン。 </param>
        /// <returns> アンロードに成功した場合はtrue。 </returns>
        Task<bool> UnloadSceneAsync(
            string sceneName,
            IProgress<float> progress,
            CancellationToken token);

        /// <summary>
        ///     ロード済みSceneのルートObjectへ依存注入と非同期初期化を行う。
        /// </summary>
        /// <param name="sceneName"> シーン名。 </param>
        /// <param name="token"> 初期化を中断するトークン。 </param>
        /// <returns> 初期化処理を表すTask。すべてのルートObjectの処理が終わってから完了する。 </returns>
        Task InitializeRootObjectsAsync(string sceneName, CancellationToken token);

        /// <summary>
        ///     ロード済みSceneのルートObjectを非アクティブにし、起こすときに戻す対象を記録する。
        /// </summary>
        /// <param name="sceneName"> シーン名。 </param>
        /// <remarks> 元から非アクティブなルートObjectは記録しない。既に眠っている場合は何もしない。 </remarks>
        void SleepScene(string sceneName);

        /// <summary>
        ///     眠らせたSceneのルートObjectをアクティブへ戻す。
        /// </summary>
        /// <param name="sceneName"> シーン名。 </param>
        /// <remarks> 眠っていない場合は何もしない。 </remarks>
        void WakeScene(string sceneName);

        /// <summary>
        ///     起こしたSceneの自動登録がPartituraへ反映されるまで待つ。
        /// </summary>
        /// <returns> 待機処理を表すTask。 </returns>
        Task WaitForAutoRegistrationAsync();

        /// <summary>
        ///     最後の1Sceneをアンロードできるよう、つなぎの空Sceneを用意する。
        /// </summary>
        void CreateBridgeScene();

        /// <summary>
        ///     つなぎの空Sceneが残っていればアンロードする。
        /// </summary>
        /// <returns> アンロード処理を表すTask。 </returns>
        Task RemoveBridgeSceneAsync();

        #endregion
    }
}
