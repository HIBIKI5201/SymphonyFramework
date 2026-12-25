using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using SymphonyFramework.Config;
using SymphonyFramework.Debugger;
using SymphonyFramework.Exceptions;
using SymphonyFramework.SuiteModule;

using UnityEngine;
using UnityEngine.SceneManagement;


using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.AttaccaModule
{
    /// <summary>
    ///     シーンのロード、アンロード、Active Scene選択を提供する公開エントリポイント。
    /// </summary>
    /// <remarks>
    ///     シーン名、<see cref="Movimento" />、<see cref="SuiteAsset" /> のどれを渡しても同じ名前のメソッドで扱う。
    ///     Suiteを受け取る側は <c>Attacca.Suite.cs</c> にある。
    /// </remarks>
    public static partial class Attacca
    {
        #region 外部向けAPI

        /// <summary>
        ///     ロードされているシーンを返す。
        /// </summary>
        /// <param name="sceneName"> 取得するシーン名。 </param>
        /// <param name="scene"> 取得できたロード済みシーン。 </param>
        /// <returns> ロード済みシーンを取得できた場合はtrue。 </returns>
        public static bool TryGetScene(string sceneName, out Scene scene)
        {
            // 初期化済みのServiceを通し、Unityの状態と追跡状態を同時に同期する。
            EnsureInitialized();
            return _service.TryGetLoadedScene(sceneName, out scene);
        }

        /// <summary>
        ///     シーンが追跡中か確認する。
        /// </summary>
        /// <param name="sceneName"> 存在を確認するシーン名。 </param>
        /// <returns> シーンが追跡中の場合はtrue。 </returns>
        public static bool IsLoaded(string sceneName)
        {
            // Entityを公開せず、Queryが生成する不変な状態の存在だけを確認する。
            EnsureInitialized();
            return _query.TryGetInfo(sceneName, out _);
        }

        /// <summary>
        ///     シーンの状態を返す。
        /// </summary>
        /// <param name="sceneName"> 状態を取得するシーン名。 </param>
        /// <param name="state"> 取得できたシーン状態。 </param>
        /// <returns> 状態を取得できた場合はtrue。 </returns>
        public static bool TryGetState(string sceneName, out LoadStateEnum state)
        {
            EnsureInitialized();

            // 追跡中ならQueryのスナップショットから状態を返し、未追跡ならNoneへ統一する。
            if (_query.TryGetInfo(sceneName, out LoadInfo sceneInfo))
            {
                state = sceneInfo.State;
                return true;
            }

            state = LoadStateEnum.None;
            return false;
        }

        /// <summary>
        ///     追跡中シーンの不変な状態スナップショット一覧を返す。
        /// </summary>
        /// <returns> シーン名のordinal昇順で並んだ変更不能な一覧。 </returns>
        public static IReadOnlyList<LoadInfo> GetSceneInfos()
        {
            // 内部Entityへの参照を漏らさず、Queryが固定した公開値だけを返す。
            EnsureInitialized();
            return _query.GetInfos();
        }

        /// <summary>
        ///     指定した追跡中シーンの不変な状態スナップショットを返す。
        /// </summary>
        /// <param name="sceneName"> 状態を取得するシーン名。 </param>
        /// <param name="sceneInfo"> 取得できた状態スナップショット。 </param>
        /// <returns> 状態を取得できた場合はtrue。 </returns>
        public static bool TryGetSceneInfo(
            string sceneName,
            out LoadInfo sceneInfo)
        {
            // 内部Entityへの参照を漏らさず、Queryが固定した公開値だけを返す。
            EnsureInitialized();
            return _query.TryGetInfo(sceneName, out sceneInfo);
        }

        /// <summary>
        ///     シーンをActive Sceneにする。
        /// </summary>
        /// <param name="sceneName"> Active Sceneにするロード済みシーン名。 </param>
        /// <returns> Active Sceneを変更できた場合はtrue。 </returns>
        public static bool SetActiveScene(string sceneName)
        {
            // UnityとRegistryのActive Scene状態をServiceで一貫して更新する。
            EnsureInitialized();
            return _service.TrySetActiveScene(sceneName);
        }

        /// <summary>
        ///     既にロード済みのシーンを指定優先度で追跡登録する。
        /// </summary>
        /// <param name="sceneName"> シーン名。 </param>
        /// <param name="priority"> 優先度。 </param>
        /// <returns> 登録に成功した場合はtrue。 </returns>
        public static bool RegisterLoadedScene(string sceneName, int priority)
        {
            EnsureInitialized();

            // 名前が無い要求はMovimentoを生成せず、登録失敗として返す既存契約を維持する。
            if (string.IsNullOrWhiteSpace(sceneName)) { return false; }

            if (IsInCrossLoad(sceneName)) { return false; }

            return _service.TryRegisterLoadedScene(
                new Movimento(sceneName, priority));
        }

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

        /// <summary>
        ///     シーンのロード完了後に一度実行するcallbackを登録する。
        /// </summary>
        /// <param name="sceneName"> ロード完了を監視するシーン名。 </param>
        /// <param name="action"> ロード完了後に実行する処理。 </param>
        public static void WhenLoaded(string sceneName, Action action)
        {
            EnsureInitialized();

            // 対象を特定できないcallbackをRegistryへ保持しない。
            if (string.IsNullOrWhiteSpace(sceneName))
            {
                throw new ArgumentException("シーン名を指定してください。", nameof(sceneName));
            }

            // 完了時まで失敗を遅らせないよう、nullの通知先は登録前に拒否する。
            if (action == null) { throw new ArgumentNullException(nameof(action)); }

            _service.RegisterAfterSceneLoad(sceneName, action);
        }

        /// <summary>
        ///     指定したシーンがロードされるまで待機する。
        /// </summary>
        /// <param name="sceneName"> ロード完了を待機するシーン名。 </param>
        /// <param name="token"> 待機を中断するためのトークン。 </param>
        /// <returns> 待機処理を表すAwaitable。 </returns>
        public static Awaitable WaitForLoadAsync(
            string sceneName,
            CancellationToken token = default)
        {
            EnsureInitialized();

            // 待機対象を特定できない名前は、フレーム待機へ入る前に同期的に拒否する。
            if (string.IsNullOrWhiteSpace(sceneName))
            {
                throw new ArgumentException("シーン名を指定してください。", nameof(sceneName));
            }

            // 指定トークンを毎フレームの待機へ伝播し、キャンセル時は待機を中断する。
            return SymphonyFramework.Utility.Awaitable.FromTask(
                _service.WaitForLoadSceneAsync(sceneName, token));
        }

        #endregion

        #region 内部処理

        private static LoadRegistry _registry;
        private static LoadService _service;
        private static LoadQuery _query;
        private static LoadViewModel _viewModel;
        private static UnityLoader _loader;

        /// <summary> Attaccaが初期化済みかどうか。 </summary>
        internal static bool IsInitialized =>
            _service != null
            && _registry != null
            && _query != null
            && _viewModel != null
            && _crossLoadService != null
            && IsSuiteInitialized;

        /// <summary> Compositionが所有する現在のScene Load ViewModel。 </summary>
        internal static LoadViewModel CurrentViewModel => _viewModel;

        /// <summary>
        ///     OrchestratorからAttaccaを初期化する。
        /// </summary>
        internal static void Initialize()
        {
            // Domain Reloadなしの再初期化でも古い購読と追跡状態を残さない。
            ResetRuntimeState();

            // Composition Rootで依存を生成し、Command、Query、ViewModelへ同じRegistryを共有する。
            _registry = new LoadRegistry();
            _loader = new UnityLoader();
            _service = new LoadService(_registry, _loader);
            _crossLoadService = new CrossLoadService(_registry, _service, _loader);
            _query = new LoadQuery(_registry);
            _viewModel = new LoadViewModel(_query, _service);
            InitializeSuite();
        }

        /// <summary>
        ///     追跡状態とServiceを破棄して未初期化状態へ戻す。
        /// </summary>
        internal static void ResetRuntimeState()
        {
            // Suiteはシーン操作を土台にするため、先に解放する。
            ResetSuiteState();

            // 購読を先に解除してから追跡状態を消し、Compositionの参照をすべて切る。
            _viewModel?.Dispose();
            _registry?.Clear();
            _loader?.Dispose();
            _crossLoadService = null;
            _loader = null;
            _viewModel = null;
            _query = null;
            _service = null;
            _registry = null;
        }

        /// <summary>
        ///     初期Sceneロード後に起動時設定を適用する。
        /// </summary>
        /// <param name="config"> 起動時のScene整理とロード設定。 </param>
        /// <returns> 起動時処理を表すTask。 </returns>
        internal static Task AfterSceneLoad(SceneLoadConfig config)
        {
            // Orchestratorの起動処理をServiceへ委譲し、設定値をそのまま渡す。
            EnsureInitialized();

            // 起動時のSuiteは初期シーンの後でロードし、そのシーンは起動時の整理で残す。
            SuiteAsset[] initializeSuites = config?.InitializeSuiteList;
            IReadOnlyCollection<string> suiteSceneNames = null;
            Func<Task<bool>> loadSuitesAsync = null;
            if (initializeSuites != null && 0 < initializeSuites.Length)
            {
                suiteSceneNames = CollectSuiteSceneNames(initializeSuites);
                loadSuitesAsync = () => LoadInitialSuitesAsync(initializeSuites);
            }

            return _service.InitializeAfterSceneLoad(
                config?.IsResetAndLoadOnPlay ?? false,
                config?.InitializeSceneList,
                config?.ResetIgnoreSceneList,
                suiteSceneNames,
                loadSuitesAsync);
        }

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
        ///     Attaccaが利用可能な状態か検証する。
        /// </summary>
        private static void EnsureInitialized()
        {
            // Compositionの一部でも欠けている場合は、不完全な状態で処理を続行させない。
            if (!IsInitialized) { throw new NotInitializedException(typeof(Attacca)); }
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

        /// <summary>
        ///     Action進捗通知を同期実行するIProgressへ変換する。
        /// </summary>
        /// <param name="action"> 既存APIから受け取った進捗通知。 </param>
        /// <returns> 変換した通知先。null入力の場合はnull。 </returns>
        internal static IProgress<float> WrapProgress(Action<float> action) =>
            action == null ? null : new ActionProgress(action);

        /// <summary>
        ///     Actionを同じ呼び出しスタックで実行する進捗adapter。
        /// </summary>
        private sealed class ActionProgress : IProgress<float>
        {
            #region 外部向けAPI

            /// <summary>
            ///     通知先Actionを指定してadapterを生成する。
            /// </summary>
            /// <param name="action"> 通知先。 </param>
            internal ActionProgress(Action<float> action)
            {
                // 進捗通知を同じ呼び出しスタックで実行するActionへ固定する。
                _action = action ?? throw new ArgumentNullException(nameof(action));
            }

            /// <inheritdoc />
            public void Report(float value)
            {
                _action.Invoke(value);
            }

            #endregion

            #region 内部処理

            private readonly Action<float> _action;

            #endregion
        }

        #endregion
    }
}
