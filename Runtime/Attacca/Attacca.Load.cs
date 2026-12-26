using System;
using System.Threading;

using SymphonyFramework.Debugger;
using SymphonyFramework.Exceptions;

using UnityEngine;
using UnityEngine.SceneManagement;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.AttaccaModule
{
    /// <remarks>
    ///     シーン名または <see cref="Movimento" /> を受け取るロードとアンロードをまとめる。
    /// </remarks>
    public static partial class Attacca
    {
        #region 外部向けAPI

        /// <summary>
        ///     Movimentoに従ってシーンをロードする。
        /// </summary>
        /// <param name="movimento"> ロードするシーン名と優先度。 </param>
        /// <param name="progress"> ロード進捗の通知先。 </param>
        /// <param name="mode"> AdditiveまたはSingle相当のロード方式。 </param>
        /// <param name="token"> ロード処理を中断するためのトークン。 </param>
        /// <returns> ロードに成功した場合はtrue。 </returns>
        /// <exception cref="ArgumentException"> Movimentoのシーン名がnull、空、空白の場合。 </exception>
        /// <exception cref="InitializationException"> ロード後の依存注入または非同期初期化に失敗した場合。 </exception>
        public static Awaitable<bool> LoadAsync(
            Movimento movimento,
            IProgress<float> progress = null,
            LoadSceneMode mode = LoadSceneMode.Additive,
            CancellationToken token = default)
        {
            // 同期的に引数を検証してから、指定トークンをServiceの全待機処理へ伝播する。
            EnsureInitialized();
            ValidateMovimento(movimento, nameof(movimento));
            if (IsBlockedByCrossLoad(movimento.SceneName, mode)) { return SymphonyFramework.Utility.Awaitable.FromResult(false); }

            return SymphonyFramework.Utility.Awaitable.FromTask(
                _service.LoadScene(
                    movimento,
                    progress,
                    mode,
                    token));
        }

        /// <summary>
        ///     シーンをロードする。
        /// </summary>
        /// <param name="sceneName"> シーン名。 </param>
        /// <param name="progress"> ロード進捗の通知先。 </param>
        /// <param name="mode"> AdditiveまたはSingle相当のロード方式。 </param>
        /// <param name="priority"> ロード後のActive Scene選択に使用する優先度。 </param>
        /// <param name="token"> ロード処理を中断するためのトークン。 </param>
        /// <returns> ロードに成功した場合はtrue。 </returns>
        /// <exception cref="ArgumentException"> シーン名がnull、空、空白の場合。 </exception>
        /// <exception cref="InitializationException"> ロード後の依存注入または非同期初期化に失敗した場合。 </exception>
        public static Awaitable<bool> LoadAsync(
            string sceneName,
            IProgress<float> progress = null,
            LoadSceneMode mode = LoadSceneMode.Additive,
            int priority = 0,
            CancellationToken token = default)
        {
            EnsureInitialized();

            // 公開引数をMovimentoへ変換し、指定トークンをServiceへそのまま渡す。
            Movimento request = new(sceneName, priority);
            if (IsBlockedByCrossLoad(sceneName, mode)) { return SymphonyFramework.Utility.Awaitable.FromResult(false); }

            return SymphonyFramework.Utility.Awaitable.FromTask(
                _service.LoadScene(
                    request,
                    progress,
                    mode,
                    token));
        }

        /// <summary>
        ///     複数のMovimentoをロードする。
        /// </summary>
        /// <param name="movimenti"> ロードするシーン名と優先度の一覧。 </param>
        /// <param name="progress"> 全シーンの平均進捗の通知先。 </param>
        /// <param name="token"> ロード処理を中断するためのトークン。 </param>
        /// <returns> すべてロードできた場合はtrue。 </returns>
        /// <exception cref="ArgumentNullException"> Movimentoの一覧がnullの場合。 </exception>
        /// <exception cref="ArgumentException"> Movimentoの一覧が空、または無効なシーン名を含む場合。 </exception>
        /// <exception cref="InitializationException"> ロード後の依存注入または非同期初期化に失敗した場合。 </exception>
        public static Awaitable<bool> LoadAsync(
            Movimento[] movimenti,
            IProgress<float> progress = null,
            CancellationToken token = default)
        {
            // 全入力を同期検証してから、指定トークンを各ロードと集約待機へ伝播する。
            EnsureInitialized();
            ValidateMovimenti(movimenti);
            foreach (Movimento movimento in movimenti)
            {
                if (IsInCrossLoad(movimento.SceneName)) { return SymphonyFramework.Utility.Awaitable.FromResult(false); }
            }

            return SymphonyFramework.Utility.Awaitable.FromTask(
                _service.LoadScenes(movimenti, progress, token));
        }

        /// <summary>
        ///     複数のシーンをロードする。
        /// </summary>
        /// <param name="sceneNames"> ロードするシーン名の一覧。 </param>
        /// <param name="progress"> 全シーンの平均進捗の通知先。 </param>
        /// <param name="token"> ロード処理を中断するためのトークン。 </param>
        /// <returns> すべてロードできた場合はtrue。 </returns>
        /// <exception cref="ArgumentNullException"> シーン名一覧がnullの場合。 </exception>
        /// <exception cref="ArgumentException"> シーン名一覧が空、または無効なシーン名を含む場合。 </exception>
        /// <exception cref="InitializationException"> ロード後の依存注入または非同期初期化に失敗した場合。 </exception>
        public static Awaitable<bool> LoadAsync(
            string[] sceneNames,
            IProgress<float> progress = null,
            CancellationToken token = default)
        {
            EnsureInitialized();
            ValidateSceneNames(sceneNames);
            if (IsAnyInCrossLoad(sceneNames)) { return SymphonyFramework.Utility.Awaitable.FromResult(false); }

            // 同じ既定優先度を持つMovimentoへ変換し、入力順を維持してServiceへ渡す。
            Movimento[] requests = new Movimento[sceneNames.Length];
            for (int i = 0; i < sceneNames.Length; i++) { requests[i] = new Movimento(sceneNames[i]); }

            return SymphonyFramework.Utility.Awaitable.FromTask(
                _service.LoadScenes(
                    requests,
                    progress,
                    token));
        }

        /// <summary>
        ///     シーンをアンロードする。
        /// </summary>
        /// <param name="sceneName"> シーン名。 </param>
        /// <param name="progress"> アンロード進捗の通知先。 </param>
        /// <param name="token"> アンロード処理を中断するためのトークン。 </param>
        /// <returns> アンロードに成功した場合はtrue。Suiteが保持中のシーンは警告を出してfalseを返す。 </returns>
        /// <exception cref="ArgumentException"> シーン名がnull、空、空白の場合。 </exception>
        /// <remarks> Suiteが保持中のシーンは、Suite側の状態が壊れるためアンロードしない。 </remarks>
        public static Awaitable<bool> UnloadAsync(
            string sceneName,
            IProgress<float> progress = null,
            CancellationToken token = default)
        {
            EnsureInitialized();

            // 非同期処理を開始する前に、対象を特定できない名前を同期的に拒否する。
            if (string.IsNullOrWhiteSpace(sceneName))
            {
                throw new ArgumentException("シーン名を指定してください。", nameof(sceneName));
            }

            if (IsInCrossLoad(sceneName)) { return SymphonyFramework.Utility.Awaitable.FromResult(false); }

            // Suiteが保持中のシーンは、何もアンロードせず失敗として返す。
            if (IsHeldBySuite(sceneName)) { return SymphonyFramework.Utility.Awaitable.FromResult(false); }

            // 指定トークンをアンロード待機へそのまま渡す。
            return SymphonyFramework.Utility.Awaitable.FromTask(
                _service.UnloadScene(
                    sceneName,
                    progress,
                    token));
        }

        /// <summary>
        ///     複数のシーンをアンロードする。
        /// </summary>
        /// <param name="sceneNames"> アンロードするシーン名の一覧。 </param>
        /// <param name="progress"> 全シーンの平均進捗の通知先。 </param>
        /// <param name="token"> アンロード処理を中断するためのトークン。 </param>
        /// <returns> すべてアンロードできた場合はtrue。Suiteが保持中のシーンを含む場合は、警告を出して何もアンロードせずfalseを返す。 </returns>
        /// <exception cref="ArgumentNullException"> シーン名一覧がnullの場合。 </exception>
        /// <exception cref="ArgumentException"> シーン名一覧が空、または無効なシーン名を含む場合。 </exception>
        public static Awaitable<bool> UnloadAsync(
            string[] sceneNames,
            IProgress<float> progress = null,
            CancellationToken token = default)
        {
            // 全入力を同期検証してから、指定トークンを各アンロードと集約待機へ伝播する。
            EnsureInitialized();
            ValidateSceneNames(sceneNames);

            if (IsAnyInCrossLoad(sceneNames)) { return SymphonyFramework.Utility.Awaitable.FromResult(false); }

            // 一部だけアンロードして状態を半端にしないよう、全件を開始前に確かめる。
            bool anyHeld = false;
            foreach (string sceneName in sceneNames) { anyHeld |= IsHeldBySuite(sceneName); }
            if (anyHeld) { return SymphonyFramework.Utility.Awaitable.FromResult(false); }

            return SymphonyFramework.Utility.Awaitable.FromTask(
                _service.UnloadScenes(
                    sceneNames,
                    progress,
                    token));
        }

        #endregion

        #region 内部処理

        /// <summary>
        ///     Suiteが保持中のシーンか判定し、保持中なら警告を出す。
        /// </summary>
        /// <param name="sceneName"> 判定するシーン名。 </param>
        /// <returns> Suiteが保持中の場合はtrue。 </returns>
        private static bool IsHeldBySuite(string sceneName)
        {
            if (!IsSceneHeldBySuite(sceneName)) { return false; }

            Logger.LogDirectForDebug(
                $"[{nameof(Attacca)}] {sceneName} はSuiteが保持しているためアンロードしません。Attacca.UnloadAsyncへSuiteAssetを渡してアンロードしてください。",
                LogKindEnum.Warning);
            return true;
        }

        /// <summary>
        ///     Movimentoが有効か検証する。
        /// </summary>
        /// <param name="movimento"> 検証するMovimento。 </param>
        /// <param name="parameterName"> 例外へ設定する引数名。 </param>
        private static void ValidateMovimento(
            Movimento movimento,
            string parameterName)
        {
            // Movimentoの既定値では対象を識別できないため、非同期処理の開始前に拒否する。
            if (string.IsNullOrWhiteSpace(movimento.SceneName))
            {
                throw new ArgumentException(
                    "シーン名を指定してください。",
                    parameterName);
            }
        }

        /// <summary>
        ///     Movimento一覧が有効か検証する。
        /// </summary>
        /// <param name="movimenti"> 検証するMovimento一覧。 </param>
        private static void ValidateMovimenti(Movimento[] movimenti)
        {
            // nullの一覧は空配列と区別し、呼び出し契約違反として通知する。
            if (movimenti == null) { throw new ArgumentNullException(nameof(movimenti)); }

            // 処理対象が無い呼び出しを成功として扱わない。
            if (movimenti.Length == 0)
            {
                throw new ArgumentException(
                    "ロード対象を1件以上指定してください。",
                    nameof(movimenti));
            }

            // 一部だけ処理を開始しないよう、全Movimentoを開始前に検証する。
            for (int i = 0; i < movimenti.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(movimenti[i].SceneName))
                {
                    throw new ArgumentException(
                        $"インデックス{i}のシーン名がnullまたは空です。",
                        nameof(movimenti));
                }
            }
        }

        /// <summary>
        ///     Scene名一覧が有効か検証する。
        /// </summary>
        /// <param name="sceneNames"> 検証するScene名一覧。 </param>
        private static void ValidateSceneNames(string[] sceneNames)
        {
            // nullの一覧は空配列と区別し、呼び出し契約違反として通知する。
            if (sceneNames == null) { throw new ArgumentNullException(nameof(sceneNames)); }

            // 処理対象が無い呼び出しを成功として扱わない。
            if (sceneNames.Length == 0)
            {
                throw new ArgumentException(
                    "シーン名を1件以上指定してください。",
                    nameof(sceneNames));
            }

            // 一部だけ処理を開始しないよう、全Scene名を開始前に検証する。
            for (int i = 0; i < sceneNames.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(sceneNames[i]))
                {
                    throw new ArgumentException(
                        $"インデックス{i}のシーン名がnullまたは空です。",
                        nameof(sceneNames));
                }
            }
        }

        #endregion
    }
}
