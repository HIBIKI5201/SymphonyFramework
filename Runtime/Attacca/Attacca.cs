using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using SymphonyFramework.Config;
using SymphonyFramework.Exceptions;
using SymphonyFramework.SuiteModule;

using UnityEngine;
using UnityEngine.SceneManagement;

namespace SymphonyFramework.AttaccaModule
{
    /// <summary>
    ///     シーンのロード、アンロード、Active Scene選択を提供する公開エントリポイント。
    /// </summary>
    /// <remarks>
    ///     シーン名、<see cref="Movimento" />、<see cref="SuiteAsset" /> のどれを渡しても同じ名前のメソッドで扱う。
    ///     ロードとアンロードは <c>Attacca.Load.cs</c>、Suiteを受け取る側は <c>Attacca.Suite.cs</c> にある。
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
            && IsSuiteInitialized
            && IsCrossLoadInitialized;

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
            _service = new LoadService(_registry, _loader, IsSceneHeldBySuite);
            _query = new LoadQuery(_registry, _service);
            _viewModel = new LoadViewModel(_query);
            InitializeSuite();
            InitializeCrossLoad();
        }

        /// <summary>
        ///     追跡状態とServiceを破棄して未初期化状態へ戻す。
        /// </summary>
        internal static void ResetRuntimeState()
        {
            // Suiteはシーン操作を土台にするため、先に解放する。
            ResetCrossLoadState();
            ResetSuiteState();

            // 購読を先に解除してから追跡状態を消し、Compositionの参照をすべて切る。
            _viewModel?.Dispose();
            _registry?.Clear();
            _loader?.Dispose();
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
        /// <param name="token"> 起動時処理を中断するトークン。 </param>
        /// <returns> 起動時処理を表すTask。 </returns>
        internal static Task AfterSceneLoad(SceneLoadConfig config, CancellationToken token = default)
        {
            // Orchestratorの起動処理をServiceへ委譲し、設定値をそのまま渡す。
            EnsureInitialized();

            // 起動時のSuiteは初期シーンの後でロードし、そのシーンは起動時の整理で残す。
            IReadOnlyList<SuiteAsset> initializeSuites = config?.InitializeSuiteList;
            IReadOnlyCollection<string> suiteSceneNames = null;
            Func<Task<bool>> loadSuitesAsync = null;
            if (initializeSuites != null && 0 < initializeSuites.Count)
            {
                suiteSceneNames = CollectSuiteSceneNames(initializeSuites);
                loadSuitesAsync = () => LoadInitialSuitesAsync(initializeSuites, token);
            }

            return _service.InitializeAfterSceneLoad(
                config?.IsResetAndLoadOnPlay ?? false,
                config?.InitializeSceneList,
                config?.ResetIgnoreSceneList,
                suiteSceneNames,
                loadSuitesAsync,
                token);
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
