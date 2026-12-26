using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using SymphonyFramework.AttaccaModule;

namespace SymphonyFramework.SuiteModule
{
    /// <summary>
    ///     Suiteのシーン操作を、Scene Loadサブシステムへ委譲して実装する。
    /// </summary>
    /// <remarks>
    ///     Scene Load側はSuiteを知らない。依存の向きを一方向に保つため、
    ///     契約の実装はSuite側のこの型が持つ。
    /// </remarks>
    internal sealed class LoadServiceLoader : IBlockLoader
    {
        #region 外部向けAPI

        /// <summary>
        ///     委譲先のScene Load Serviceを指定して生成する。
        /// </summary>
        /// <param name="service"> シーン操作を実行するService。 </param>
        /// <exception cref="ArgumentNullException"> serviceがnullの場合。 </exception>
        internal LoadServiceLoader(LoadService service)
        {
            // Compositionが必ず初期化済みのServiceを渡す契約であり、欠落は結線の誤りとして扱う。
            _service = service ?? throw new ArgumentNullException(nameof(service));
        }

        /// <summary>
        ///     指定したシーンが現在ロードされているか確認する。
        /// </summary>
        /// <param name="sceneName"> 確認するシーン名。 </param>
        /// <returns> ロード済みの場合はtrue。 </returns>
        public bool IsSceneLoaded(string sceneName) =>
            _service.TryGetLoadedScene(sceneName, out _);

        /// <inheritdoc />
        public bool IsSceneReady(string sceneName) => _service.IsSceneReady(sceneName);

        /// <summary>
        ///     指定した複数シーンをまとめてロードする。
        /// </summary>
        /// <param name="requests"> ロードするシーン名と優先度の一覧。 </param>
        /// <param name="progress"> 平均進捗の通知先。 </param>
        /// <param name="token"> 処理を中断するトークン。 </param>
        /// <returns> すべてロードできた場合はtrue。 </returns>
        public Task<bool> LoadScenesAsync(
            IReadOnlyList<SuiteSceneRequest> requests,
            IProgress<float> progress,
            CancellationToken token)
        {
            return _service.LoadScenes(Array.ConvertAll(ToArray(requests), ToMovimento), progress, token);
        }

        /// <summary>
        ///     指定した複数シーンをまとめてアンロードする。
        /// </summary>
        /// <param name="sceneNames"> アンロードするシーン名の一覧。 </param>
        /// <param name="progress"> 平均進捗の通知先。 </param>
        /// <param name="token"> 処理を中断するトークン。 </param>
        /// <returns> すべてアンロードできた場合はtrue。 </returns>
        public Task<bool> UnloadScenesAsync(
            IReadOnlyList<string> sceneNames,
            IProgress<float> progress,
            CancellationToken token)
        {
            return _service.UnloadScenes(ToArray(sceneNames), progress, token);
        }

        /// <inheritdoc />
        public async Task<bool> LoadHeldScenesAsync(
            IReadOnlyList<SuiteSceneRequest> requests,
            IProgress<float> progress)
        {
            float[] progresses = new float[requests.Count];
            Task<bool>[] loadTasks = new Task<bool>[requests.Count];
            for (int i = 0; i < requests.Count; i++)
            {
                int index = i;
                loadTasks[i] = _service.LoadHeldScene(
                    ToMovimento(requests[i]),
                    true,
                    new CallbackProgress(value =>
                    {
                        progresses[index] = value;
                        progress?.Report(Average(progresses));
                    }));
            }

            // 後から現れるシーンを残さないよう、失敗があっても全件の終了を待つ。
            bool[] results = await Task.WhenAll(loadTasks);
            return Array.TrueForAll(results, isLoaded => isLoaded);
        }

        /// <inheritdoc />
        public Task FinishHeldScenesAsync(IReadOnlyList<SuiteSceneRequest> requests)
        {
            Task[] finishTasks = new Task[requests.Count];
            for (int i = 0; i < requests.Count; i++)
            {
                finishTasks[i] = _service.FinishHeldScene(ToMovimento(requests[i]));
            }

            return Task.WhenAll(finishTasks);
        }

        /// <inheritdoc />
        public void WakeScene(string sceneName) => _service.WakeScene(sceneName);

        #endregion

        #region 内部処理

        private readonly LoadService _service;

        /// <summary>
        ///     Suiteの要求を、境界でだけScene Load側の型へ変換する。
        /// </summary>
        /// <param name="request"> 変換する要求。 </param>
        /// <returns> 同じシーン名と優先度の指定。 </returns>
        private static Movimento ToMovimento(SuiteSceneRequest request) =>
            new(request.SceneName, request.Priority);

        /// <summary>
        ///     進捗の平均を求める。
        /// </summary>
        /// <param name="values"> 1件以上の進捗。 </param>
        /// <returns> 平均値。 </returns>
        private static float Average(float[] values)
        {
            float sum = 0f;
            foreach (float value in values) { sum += value; }

            return sum / values.Length;
        }

        /// <summary>
        ///     読み取り専用の一覧を配列へ写す。
        /// </summary>
        /// <typeparam name="T"> 要素の型。 </typeparam>
        /// <param name="source"> コピー元の一覧。 </param>
        /// <returns> 同じ順序の配列。 </returns>
        private static T[] ToArray<T>(IReadOnlyList<T> source)
        {
            if (source == null) { return Array.Empty<T>(); }

            T[] snapshot = new T[source.Count];
            for (int index = 0; index < source.Count; index++)
            {
                snapshot[index] = source[index];
            }

            return snapshot;
        }

        #endregion
    }
}
