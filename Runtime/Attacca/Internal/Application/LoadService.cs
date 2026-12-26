using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using UnityEngine;
using UnityEngine.SceneManagement;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.AttaccaModule
{
    /// <summary>
    ///     Scene Loadの処理順、状態遷移、優先度判断を実行する。
    /// </summary>
    internal sealed class LoadService
    {
        #region 外部向けAPI

        /// <summary>
        ///     状態保存先とUnity Scene操作契約を指定してServiceを生成する。
        /// </summary>
        /// <param name="registry"> シーンEntityの保存先。 </param>
        /// <param name="loader"> Unity Scene操作の契約。 </param>
        /// <param name="isHeldScene"> 保持されていて、Single相当のロードでも残すシーンかを返す判定。省略すると何も残さない。 </param>
        internal LoadService(
            LoadRegistry registry,
            ILoader loader,
            Func<string, bool> isHeldScene = null)
        {
            // 状態の所有者とUnity操作境界を同じServiceの生存期間へ固定する。
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _loader = loader ?? throw new ArgumentNullException(nameof(loader));
            _isHeldScene = isHeldScene ?? (_ => false);
        }

        /// <summary> 観測可能なScene Load状態が変化したときに発行される。 </summary>
        internal event Action OnStateChanged;

        /// <summary>
        ///     指定したロード済みSceneを取得し、追跡状態を同期する。
        /// </summary>
        /// <param name="sceneName"> シーン名。 </param>
        /// <param name="scene"> 取得できたScene。 </param>
        /// <returns> 取得できた場合はtrue。 </returns>
        internal bool TryGetLoadedScene(string sceneName, out Scene scene)
        {
            scene = default;
            // 名前が無い要求はUnityへ問い合わせず、追跡状態も変更しない。
            if (string.IsNullOrWhiteSpace(sceneName)) { return false; }

            // Unityの実状態を正とし、追跡漏れまたは古い追跡を照合する。
            if (_loader.TryGetLoadedScene(sceneName, out scene))
            {
                if (!_registry.Contains(sceneName))
                {
                    // Unityにだけ存在するSceneを完了状態として追跡へ追加する。
                    _registry.RegisterLoaded(new Movimento(sceneName));
                    NotifyStateChanged();
                }

                return true;
            }

            // Unityに存在しない追跡は古いため削除し、表示状態も同期する。
            RemoveStaleTracking(sceneName);
            return false;
        }

        /// <summary>
        ///     指定したSceneが初期化まで終わり、使える状態か確認する。
        /// </summary>
        /// <param name="sceneName"> シーン名。 </param>
        /// <returns> ロードと初期化が完了している場合はtrue。 </returns>
        internal bool IsSceneReady(string sceneName) =>
            TryGetLoadedScene(sceneName, out _)
            && _registry.TryGet(sceneName, out LoadEntity entity)
            && entity.State == LoadStateEnum.Complete;

        /// <summary>
        ///     指定したロード済みSceneをActive Sceneへ切り替える。
        /// </summary>
        /// <param name="sceneName"> シーン名。 </param>
        /// <returns> 切り替えられた場合はtrue。 </returns>
        internal bool TrySetActiveScene(string sceneName)
        {
            // 名前が無いかUnityに存在しないSceneはActive化できず、残っている追跡も除去する。
            if (string.IsNullOrWhiteSpace(sceneName)
                || !_loader.TryGetLoadedScene(sceneName, out _))
            {
                RemoveStaleTracking(sceneName);
                return false;
            }

            // Unityにだけ存在するSceneは、Active化前に完了状態として追跡へ追加する。
            if (!_registry.TryGet(sceneName, out LoadEntity entity))
            {
                entity = _registry.RegisterLoaded(new Movimento(sceneName));
                NotifyStateChanged();
            }

            // Unity側のActive Scene変更が失敗した場合はRegistryへ成功状態を記録しない。
            if (!_loader.TrySetActiveScene(sceneName)) { return false; }

            // Unityの変更が確定してからRegistryと表示状態を同期する。
            if (_registry.SetActiveScene(entity.Name)) { NotifyStateChanged(); }

            return true;
        }

        /// <summary>
        ///     既にロード済みのSceneを指定優先度で追跡登録する。
        /// </summary>
        /// <param name="request"> シーン名と優先度。 </param>
        /// <returns> 登録できた場合はtrue。 </returns>
        internal bool TryRegisterLoadedScene(Movimento request)
        {
            // RegistryやUnityへ触れる前にRequestの同一性を検証する。
            ValidateRequest(request, nameof(request));

            // Unityに存在しないSceneは追跡へ残さず、登録失敗として返す。
            if (!_loader.TryGetLoadedScene(request.SceneName, out _))
            {
                RemoveStaleTracking(request.SceneName);
                return false;
            }

            // 初期化中またはアンロード中のSceneを、完了したことにしない。
            if (_registry.TryGet(request.SceneName, out LoadEntity tracked)
                && tracked.State != LoadStateEnum.Complete)
            {
                if (tracked.UpdatePriority(request.Priority)) { NotifyStateChanged(); }

                return tracked.State == LoadStateEnum.Loading;
            }

            // Unityで確認できたSceneを完了状態として追跡し、優先度も更新する。
            _registry.RegisterLoaded(request);
            NotifyStateChanged();

            // UnityのActive Sceneと一致する場合だけ、Registry側のActive情報も同じ優先度へ揃える。
            if (string.Equals(
                _loader.ActiveSceneName,
                request.SceneName,
                StringComparison.Ordinal)
                && _registry.SetActiveScene(request.SceneName))
            {
                NotifyStateChanged();
            }

            return true;
        }

        /// <summary>
        ///     指定したSceneをロードする。
        /// </summary>
        /// <param name="request"> ロード対象と優先度。 </param>
        /// <param name="progress"> 進捗の通知先。 </param>
        /// <param name="mode"> AdditiveまたはSingle相当のロード方式。 </param>
        /// <param name="token"> 待機を中断するトークン。 </param>
        /// <returns> ロードに成功した場合はtrue。 </returns>
        /// <remarks>
        ///     同じSceneのロードが進行中なら、二重にロードせずその完了を待つ。優先度は先に始めた要求に従う。
        ///     待つ呼び出し側が全員キャンセルすると、ロードの終了を待ってSceneを片付ける。
        /// </remarks>
        internal async Task<bool> LoadScene(
            Movimento request,
            IProgress<float> progress = null,
            LoadSceneMode mode = LoadSceneMode.Additive,
            CancellationToken token = default)
        {
            // 状態を変更する前にRequestを検証し、無効な非同期処理を開始しない。
            ValidateRequest(request, nameof(request));

            while (true)
            {
                // 見捨てられたロードは片付けまで待ち、改めてロードする。
                if (_loads.TryGetValue(request.SceneName, out SceneOperation loading))
                {
                    if (!loading.IsAbandoned)
                    {
                        return await JoinLoad(loading, request.SceneName, progress, mode, token);
                    }

                    await SharedTaskWaiter.WaitUntilSettledAsync(loading.Completion, token);
                    continue;
                }

                if (!_unloads.TryGetValue(request.SceneName, out SceneOperation unloading)) { break; }

                await SharedTaskWaiter.WaitUntilSettledAsync(unloading.Completion, token);
            }

            // 追跡済みかつUnityにも存在するSceneは再ロードせず、優先度に応じてActive化する。
            bool hasTrackedScene =
                _registry.TryGet(request.SceneName, out LoadEntity trackedEntity);
            if (hasTrackedScene
                && _loader.TryGetLoadedScene(request.SceneName, out _))
            {
                // 切り替えの失敗で眠ったまま残ったSceneを、ロード済みとして返す前に起こす。
                _loader.WakeScene(request.SceneName);
                if (_registry.ActiveScenePriority <= trackedEntity.Priority) { TrySetActiveScene(request.SceneName); }

                // 既にロード済みでも、完了待ちcallbackは一度だけ解放する。
                _registry.TakeLoadedAction(request.SceneName)?.Invoke();
                return true;
            }

            // Unityにだけ存在するSceneは再ロードせず、追跡状態を完了へ同期する。
            if (_loader.TryGetLoadedScene(request.SceneName, out _))
            {
                int priority = hasTrackedScene ? trackedEntity.Priority : request.Priority;
                LoadEntity loadedEntity = _registry.RegisterLoaded(
                    new Movimento(request.SceneName, priority));
                NotifyStateChanged();

                if (_registry.ActiveScenePriority <= loadedEntity.Priority) { TrySetActiveScene(request.SceneName); }

                // 同期完了後に、登録済みの完了待ちcallbackを一度だけ解放する。
                _registry.TakeLoadedAction(request.SceneName)?.Invoke();
                return true;
            }

            // Unityに存在しない古い追跡は削除してから、新しいロード状態を登録する。
            if (hasTrackedScene && _registry.Remove(request.SceneName)) { NotifyStateChanged(); }

            token.ThrowIfCancellationRequested();

            // 同期的に届く進捗も受け取れるよう、待つ側として加わってから処理を始める。
            SceneOperation operation = new(mode == LoadSceneMode.Single);
            _loads.Add(request.SceneName, operation);
            Task<bool> waiting = operation.WaitAsync(progress, token);
            _ = RunOperation(_loads, request.SceneName, operation, () => ExecuteLoad(request, operation));
            return await waiting;
        }

        /// <summary>
        ///     Sceneをロードし、完了状態へ進めずに止める。
        /// </summary>
        /// <param name="request"> ロード対象と優先度。Unityに未ロードであること。 </param>
        /// <param name="isDormant"> ルートObjectを眠らせておく場合はtrue。 </param>
        /// <param name="progress"> 進捗の通知先。 </param>
        /// <returns> ロードに成功した場合はtrue。 </returns>
        /// <remarks>
        ///     Unityのロードは中断できないため、トークンを受け取らない。
        ///     成功後は <see cref="FinishHeldScene" /> で完了させるか、<see cref="UnloadScene" /> で片付ける。
        /// </remarks>
        internal async Task<bool> LoadHeldScene(
            Movimento request,
            bool isDormant,
            IProgress<float> progress)
        {
            ValidateRequest(request, nameof(request));
            return await RunSceneLoad(request, isDormant, progress) != null;
        }

        /// <summary>
        ///     止めておいたSceneを起こし、完了通知と初期化まで進める。
        /// </summary>
        /// <param name="request"> <see cref="LoadHeldScene" /> へ渡したロード対象。 </param>
        /// <returns> 初期化の完了までを表すTask。 </returns>
        /// <exception cref="InitializationException"> 依存注入または非同期初期化に失敗した場合。 </exception>
        internal async Task FinishHeldScene(Movimento request)
        {
            // 起こすと積まれる自動登録が反映されてから、同じScene内のサービスも注入できるようにする。
            _loader.WakeScene(request.SceneName);
            await _loader.WaitForAutoRegistrationAsync();

            // 初期化に失敗したSceneを、完了したものとして通知しない。
            await _loader.InitializeRootObjectsAsync(request.SceneName, CancellationToken.None);

            // 待機中に追跡が外れていても、Unityの実状態に合わせて完了状態へ確定する。
            _registry.RegisterLoaded(request);
            NotifyStateChanged();
            _registry.TakeLoadedAction(request.SceneName)?.Invoke();
        }

        /// <summary>
        ///     眠っているSceneを起こす。
        /// </summary>
        /// <param name="sceneName"> シーン名。 </param>
        /// <remarks> 眠っていない場合は何もしない。 </remarks>
        internal void WakeScene(string sceneName) => _loader.WakeScene(sceneName);

        /// <summary>
        ///     指定した複数Sceneをロードする。
        /// </summary>
        /// <param name="requests"> ロード対象と優先度の一覧。 </param>
        /// <param name="progress"> 平均進捗の通知先。 </param>
        /// <param name="token"> 処理を中断するトークン。 </param>
        /// <returns> すべてロードできた場合はtrue。 </returns>
        internal async Task<bool> LoadScenes(
            Movimento[] requests,
            IProgress<float> progress = null,
            CancellationToken token = default)
        {
            // 一部だけ処理を開始しないよう、全Requestを開始前に検証する。
            ValidateRequests(requests, nameof(requests));

            Task<bool>[] loadTasks = new Task<bool>[requests.Length];
            float[] progresses = new float[requests.Length];

            // 各Sceneのロードを並行して開始し、指定トークンをすべての処理へ伝播する。
            for (int i = 0; i < requests.Length; i++)
            {
                int index = i;
                loadTasks[i] = LoadScene(
                    requests[i],
                    new CallbackProgress(value => progresses[index] = value),
                    token: token);
            }

            // 全Taskの状態を監視しながら平均進捗を通知し、キャンセル時は待機を中断する。
            await WaitForAll(
                loadTasks,
                progresses,
                progress,
                token);

            // WaitForAllで全件完了済みだが、faultedの場合に元例外をそのまま伝播させるため
            // Task.Resultではなくawaitで取り出す。Resultだとキャンセルや例外が
            // AggregateExceptionへ包まれ、ValueTask時代の伝播と変わってしまう。
            for (int i = 0; i < loadTasks.Length; i++)
            {
                if (!await loadTasks[i]) { return false; }
            }

            return true;
        }

        /// <summary>
        ///     指定したSceneをアンロードする。
        /// </summary>
        /// <param name="sceneName"> シーン名。 </param>
        /// <param name="progress"> 進捗の通知先。 </param>
        /// <param name="token"> 待機を中断するトークン。始まったアンロードは最後まで進む。 </param>
        /// <returns> アンロードに成功した場合はtrue。 </returns>
        /// <remarks> ロード中のSceneは、ロードの終了を待ってからアンロードする。 </remarks>
        internal async Task<bool> UnloadScene(
            string sceneName,
            IProgress<float> progress = null,
            CancellationToken token = default)
        {
            // 名前が無い要求はUnityへ渡さず、追跡状態も変更しない。
            if (string.IsNullOrWhiteSpace(sceneName)) { return false; }

            while (_loads.TryGetValue(sceneName, out SceneOperation loading))
            {
                await SharedTaskWaiter.WaitUntilSettledAsync(loading.Completion, token);
            }

            if (_unloads.TryGetValue(sceneName, out SceneOperation unloading))
            {
                return await unloading.WaitAsync(progress, token);
            }

            // Unityに存在しないSceneは、残っている追跡だけを片付ける。
            if (!_loader.TryGetLoadedScene(sceneName, out _))
            {
                if (_registry.Remove(sceneName)) { NotifyStateChanged(); }

                return true;
            }

            token.ThrowIfCancellationRequested();

            // Unityのアンロードは引き返せないため、待つ側がいなくなっても最後まで進める。
            SceneOperation operation = new();
            operation.Commit();
            _unloads.Add(sceneName, operation);
            Task<bool> waiting = operation.WaitAsync(progress, token);
            _ = RunOperation(_unloads, sceneName, operation, () => RunSceneUnload(sceneName, operation));
            return await waiting;
        }

        /// <summary>
        ///     指定した複数Sceneをアンロードする。
        /// </summary>
        /// <param name="sceneNames"> アンロード対象名の一覧。 </param>
        /// <param name="progress"> 平均進捗の通知先。 </param>
        /// <param name="token"> 処理を中断するトークン。 </param>
        /// <returns> すべてアンロードできた場合はtrue。 </returns>
        internal async Task<bool> UnloadScenes(
            string[] sceneNames,
            IProgress<float> progress = null,
            CancellationToken token = default)
        {
            // 一部だけ処理を開始しないよう、全Scene名を開始前に検証する。
            ValidateSceneNames(sceneNames, nameof(sceneNames));

            Task<bool>[] unloadTasks = new Task<bool>[sceneNames.Length];
            float[] progresses = new float[sceneNames.Length];

            // 各Sceneのアンロードを並行して開始し、指定トークンをすべての処理へ伝播する。
            for (int i = 0; i < sceneNames.Length; i++)
            {
                int index = i;
                unloadTasks[i] = UnloadScene(
                    sceneNames[i],
                    new CallbackProgress(value => progresses[index] = value),
                    token);
            }

            // 全Taskの状態を監視しながら平均進捗を通知し、キャンセル時は待機を中断する。
            await WaitForAll(
                unloadTasks,
                progresses,
                progress,
                token);

            for (int i = 0; i < unloadTasks.Length; i++)
            {
                if (!await unloadTasks[i]) { return false; }
            }

            return true;
        }

        /// <summary>
        ///     シーンのロード完了後に一度実行するcallbackを登録する。
        /// </summary>
        /// <param name="sceneName"> シーン名。 </param>
        /// <param name="action"> 実行するcallback。 </param>
        internal void RegisterAfterSceneLoad(string sceneName, Action action)
        {
            // 既に完了済みなら即時実行し、未完了ならRegistryへ一度だけの通知として保持する。
            if (_registry.RegisterLoadedAction(sceneName, action)) { action.Invoke(); }
        }

        /// <summary>
        ///     指定したSceneがロード完了状態になるまで待機する。
        /// </summary>
        /// <param name="sceneName"> シーン名。 </param>
        /// <param name="token"> 待機を中断するトークン。 </param>
        /// <returns> 待機処理を表すTask。 </returns>
        internal async Task WaitForLoadSceneAsync(
            string sceneName,
            CancellationToken token = default)
        {
            // 使えないアンロード中も含め、完了状態になるまで次フレームへ進める。
            while (!_registry.TryGet(sceneName, out LoadEntity entity)
                || entity.State != LoadStateEnum.Complete)
            {
                await Awaitable.NextFrameAsync(token);
            }
        }

        /// <summary>
        ///     Unityのロード済みScene一覧からRegistryを同期する。
        /// </summary>
        internal void SynchronizeLoadedScenes()
        {
            // UnityのScene一覧とActive Sceneを同じ同期単位でRegistryへ反映する。
            if (_registry.Synchronize(
                _loader.GetLoadedSceneNames(),
                _loader.ActiveSceneName))
            {
                NotifyStateChanged();
            }
        }

        /// <summary>
        ///     起動時設定に従って初期Sceneをロードし、対象外のSceneを整理する。
        /// </summary>
        /// <param name="isResetAndLoadOnPlay"> Sceneの整理と初期ロードを行うか。 </param>
        /// <param name="initializeSceneNames"> 初期ロードするScene名。 </param>
        /// <param name="resetIgnoreSceneNames"> 整理時に残すScene名。 </param>
        /// <param name="extraKeepSceneNames"> 初期Sceneの後でロードするSuiteのScene名。整理時に残す。 </param>
        /// <param name="loadExtraAsync"> 初期Sceneのロード後、整理の前に実行する追加ロード。 </param>
        /// <param name="token"> 起動時処理を中断するトークン。 </param>
        /// <returns> 起動時処理を表すTask。 </returns>
        internal async Task InitializeAfterSceneLoad(
            bool isResetAndLoadOnPlay,
            IReadOnlyList<string> initializeSceneNames,
            IReadOnlyList<string> resetIgnoreSceneNames,
            IReadOnlyCollection<string> extraKeepSceneNames = null,
            Func<Task<bool>> loadExtraAsync = null,
            CancellationToken token = default)
        {
            // 起動時点のUnity状態を先に取り込み、以後の整理対象を正しい一覧から決める。
            SynchronizeLoadedScenes();

            bool hasInitializeScenes = initializeSceneNames != null && 0 < initializeSceneNames.Count;
            bool hasExtraLoad = loadExtraAsync != null;

            // リセット無効、または初期SceneもSuiteも未指定なら、同期だけで起動時処理を終える。
            if (!isResetAndLoadOnPlay || (!hasInitializeScenes && !hasExtraLoad)) { return; }

            if (hasInitializeScenes)
            {
                ValidateSceneNames(initializeSceneNames, nameof(initializeSceneNames));
            }

            HashSet<string> scenesToKeep = hasInitializeScenes
                ? new HashSet<string>(initializeSceneNames, StringComparer.Ordinal)
                : new HashSet<string>(StringComparer.Ordinal);

            // Suiteがロードするシーンも、起動時の整理で消さない。
            if (extraKeepSceneNames != null)
            {
                foreach (string sceneName in extraKeepSceneNames)
                {
                    if (!string.IsNullOrWhiteSpace(sceneName)) { scenesToKeep.Add(sceneName); }
                }
            }

            // 無効な除外名は無視し、有効なSceneだけを保持対象へ追加する。
            if (resetIgnoreSceneNames != null)
            {
                for (int i = 0; i < resetIgnoreSceneNames.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(resetIgnoreSceneNames[i]))
                    {
                        scenesToKeep.Add(resetIgnoreSceneNames[i]);
                    }
                }
            }

            // 初期Sceneと除外Sceneのどちらにも含まれない追跡中Sceneを整理対象にする。
            List<string> unloadSceneNames = new();
            foreach (KeyValuePair<string, LoadEntity> pair in _registry.Entities)
            {
                if (!scenesToKeep.Contains(pair.Key)) { unloadSceneNames.Add(pair.Key); }
            }

            // 設定順を維持して初期SceneのRequestへ変換する。
            int initializeCount = hasInitializeScenes ? initializeSceneNames.Count : 0;
            Movimento[] requests = new Movimento[initializeCount];
            for (int i = 0; i < initializeCount; i++)
            {
                requests[i] = new Movimento(initializeSceneNames[i]);
            }

            // Unityは最後の1シーンをアンロードできないため、整理対象がロード済みシーンの
            // 全件になる構成ではアンロード先行が成立しない。ロードを先に行い、初期シーンが
            // 残ることを保証してからアンロードする。ロード済みシーンの数で順序を変えず、
            // どの構成でも同じ順序にする。LoadSceneMode.SingleのResetSceneとも順序が揃う。

            // 置き換え先が用意できていない状態で現在のシーンを捨てない。
            // ロード失敗自体はUnitySceneLoaderがエラーログで通知済み。
            if (0 < requests.Length && !await LoadScenes(requests, token: token)) { return; }

            // 初期シーンの後でSuiteをロードする。失敗した場合も置き換え先が揃っていないため整理しない。
            if (hasExtraLoad && !await loadExtraAsync()) { return; }

            // 終了処理が始まった後に、残っているシーンへ触れない。
            token.ThrowIfCancellationRequested();

            // 整理対象がある場合だけ、置き換え先のロード完了後にアンロードする。
            if (0 < unloadSceneNames.Count) { await UnloadScenes(unloadSceneNames.ToArray(), token: token); }
        }

        #endregion

        #region 内部処理

        private readonly LoadRegistry _registry;
        private readonly ILoader _loader;
        private readonly Func<string, bool> _isHeldScene;

        private readonly Dictionary<string, SceneOperation> _loads = new(StringComparer.Ordinal);
        private readonly Dictionary<string, SceneOperation> _unloads = new(StringComparer.Ordinal);

        /// <summary>
        ///     進行中のロードへ合流する。
        /// </summary>
        /// <param name="loading"> 進行中のロード。 </param>
        /// <param name="sceneName"> シーン名。 </param>
        /// <param name="progress"> 進捗の通知先。 </param>
        /// <param name="mode"> 呼び出し側が求めるロード方式。 </param>
        /// <param name="token"> 待機を中断するトークン。 </param>
        /// <returns> ロードに成功した場合はtrue。 </returns>
        private async Task<bool> JoinLoad(
            SceneOperation loading,
            string sceneName,
            IProgress<float> progress,
            LoadSceneMode mode,
            CancellationToken token)
        {
            if (!await loading.WaitAsync(progress, token)) { return false; }

            // Additiveのロードへ合流したSingleの要求は、残りの整理だけを引き受ける。
            if (mode == LoadSceneMode.Single && !loading.IsSingle)
            {
                await UnloadReplacedScenes(CollectReplacedScenes(sceneName), token);
            }

            return true;
        }

        /// <summary>
        ///     共有する処理を実行し、進行中の一覧から外してから結果を伝える。
        /// </summary>
        /// <param name="operations"> 進行中の一覧。 </param>
        /// <param name="sceneName"> シーン名。 </param>
        /// <param name="operation"> 結果を伝える共有処理。 </param>
        /// <param name="execute"> 実行する処理。 </param>
        /// <returns> 実行を表すTask。例外は共有処理へ渡し、ここからは投げない。 </returns>
        private static async Task RunOperation(
            Dictionary<string, SceneOperation> operations,
            string sceneName,
            SceneOperation operation,
            Func<Task<bool>> execute)
        {
            bool result = false;
            Exception failure = null;
            try
            {
                result = await execute();
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            // 先に一覧から外し、完了を待っていた次の要求が古い処理へ合流しないようにする。
            operations.Remove(sceneName);
            if (failure == null)
            {
                operation.Complete(result);
                return;
            }

            // 見捨てられた処理の失敗は受け取る相手がいないため、ここで記録する。
            if (operation.IsAbandoned && failure is not OperationCanceledException) { Logger.LogException(failure); }

            operation.Fail(failure);
        }

        /// <summary>
        ///     Sceneのロードから初期化、完了通知までを実行する。
        /// </summary>
        /// <param name="request"> ロード対象と優先度。 </param>
        /// <param name="operation"> 呼び出し側と共有する処理。 </param>
        /// <returns> ロードに成功した場合はtrue。 </returns>
        private async Task<bool> ExecuteLoad(Movimento request, SceneOperation operation)
        {
            // Singleでは前のSceneを止めてから動かすため、眠らせてロードする。
            LoadEntity entity = await RunSceneLoad(request, operation.IsSingle, operation);
            if (entity == null) { return false; }

            string previousActive = _registry.ActiveSceneName;
            List<string> replacedSceneNames = null;
            try
            {
                operation.AbandonmentToken.ThrowIfCancellationRequested();

                if (operation.IsSingle)
                {
                    replacedSceneNames = CollectReplacedScenes(request.SceneName);
                    await ReplaceScenes(request, replacedSceneNames, previousActive);
                    operation.AbandonmentToken.ThrowIfCancellationRequested();
                }

                await _loader.InitializeRootObjectsAsync(request.SceneName, operation.AbandonmentToken);
                operation.AbandonmentToken.ThrowIfCancellationRequested();
            }
            catch
            {
                if (replacedSceneNames != null)
                {
                    RestoreReplacedScenes(request.SceneName, replacedSceneNames, previousActive);
                }

                await DiscardFailedScene(request.SceneName);
                throw;
            }

            // ここから先は前のSceneを消すため引き返せない。
            operation.Commit();

            // 起動時の同期で追跡が作り直されていても、Registryが持つ側を完了状態にする。
            entity = _registry.RegisterLoaded(new Movimento(request.SceneName, entity.Priority));
            NotifyStateChanged();

            if (operation.IsSingle) { await UnloadReplacedScenes(replacedSceneNames, CancellationToken.None); }

            // 現在のActive Scene以上の優先度なら、ロード済みSceneをActive候補として選ぶ。
            if (_registry.ActiveScenePriority <= entity.Priority) { TrySetActiveScene(request.SceneName); }

            _registry.TakeLoadedAction(request.SceneName)?.Invoke();
            return true;
        }

        /// <summary>
        ///     Single相当のロードで置き換えるSceneを集める。
        /// </summary>
        /// <param name="sceneNameToKeep"> 残すScene名。 </param>
        /// <returns> ロード完了済みで、どこからも保持されていないScene名。 </returns>
        private List<string> CollectReplacedScenes(string sceneNameToKeep)
        {
            List<string> sceneNames = new();
            foreach (KeyValuePair<string, LoadEntity> pair in _registry.Entities)
            {
                // 処理中のSceneを含めると、互いの完了を待ち合って止まる場合がある。
                if (pair.Value.State == LoadStateEnum.Complete
                    && !string.Equals(pair.Key, sceneNameToKeep, StringComparison.Ordinal)
                    && !_isHeldScene(pair.Key))
                {
                    sceneNames.Add(pair.Key);
                }
            }

            return sceneNames;
        }

        /// <summary>
        ///     置き換えるSceneを眠らせてから、ロードしたSceneを起こす。
        /// </summary>
        /// <param name="request"> ロードしたScene。 </param>
        /// <param name="replacedSceneNames"> 置き換えるScene名。 </param>
        /// <param name="previousActive"> ロード前のActive Scene名。 </param>
        /// <returns> 自動登録の反映までを表すTask。 </returns>
        private async Task ReplaceScenes(
            Movimento request,
            List<string> replacedSceneNames,
            string previousActive)
        {
            // OnDisableで登録を外してから起こし、同じ型のサービスを入れ替えられるようにする。
            foreach (string sceneName in replacedSceneNames) { _loader.SleepScene(sceneName); }

            // 初期化中に生成したObjectが、これから消すActive Sceneへ入らないようにする。
            if (replacedSceneNames.Contains(previousActive)
                || _registry.ActiveScenePriority <= request.Priority)
            {
                TrySetActiveScene(request.SceneName);
            }

            _loader.WakeScene(request.SceneName);
            await _loader.WaitForAutoRegistrationAsync();
        }

        /// <summary>
        ///     置き換えを取りやめ、眠らせたSceneとActive Sceneを元へ戻す。
        /// </summary>
        /// <param name="failedSceneName"> 使えなかったScene名。 </param>
        /// <param name="replacedSceneNames"> 眠らせたScene名。 </param>
        /// <param name="previousActive"> ロード前のActive Scene名。 </param>
        private void RestoreReplacedScenes(
            string failedSceneName,
            List<string> replacedSceneNames,
            string previousActive)
        {
            // 先に眠らせて登録を空けてから、前のSceneを起こす。
            _loader.SleepScene(failedSceneName);
            foreach (string sceneName in replacedSceneNames) { _loader.WakeScene(sceneName); }

            if (!string.IsNullOrEmpty(previousActive)) { TrySetActiveScene(previousActive); }
        }

        /// <summary>
        ///     置き換えたSceneをアンロードする。
        /// </summary>
        /// <param name="sceneNames"> アンロードするScene名。 </param>
        /// <param name="token"> 待機を中断するトークン。 </param>
        /// <returns> アンロード処理を表すTask。 </returns>
        private async Task UnloadReplacedScenes(List<string> sceneNames, CancellationToken token)
        {
            // 初期化中に保持されたSceneは残し、眠らせたままにしない。
            for (int i = sceneNames.Count - 1; 0 <= i; i--)
            {
                if (!_isHeldScene(sceneNames[i])) { continue; }

                _loader.WakeScene(sceneNames[i]);
                sceneNames.RemoveAt(i);
            }

            if (0 < sceneNames.Count) { await UnloadScenes(sceneNames.ToArray(), token: token); }
        }

        /// <summary>
        ///     初期化を終えられなかったSceneを片付ける。
        /// </summary>
        /// <param name="sceneName"> 片付けるScene名。 </param>
        /// <returns> 片付けを表すTask。 </returns>
        private async Task DiscardFailedScene(string sceneName)
        {
            try
            {
                await RunSceneUnload(sceneName, null);
            }
            catch (Exception exception)
            {
                // 片付けの失敗で、呼び出し側へ伝える元の例外を隠さない。
                Logger.LogException(exception);
            }
        }

        /// <summary>
        ///     Unityに存在しないSceneの古い追跡を外す。
        /// </summary>
        /// <param name="sceneName"> シーン名。 </param>
        private void RemoveStaleTracking(string sceneName)
        {
            // ロード中のSceneはUnityにまだ現れないため、進行中の追跡は処理を実行する側へ任せる。
            if (_registry.TryGet(sceneName, out LoadEntity entity)
                && entity.State == LoadStateEnum.Complete
                && _registry.Remove(sceneName))
            {
                NotifyStateChanged();
            }
        }

        /// <summary>
        ///     追跡を始めてUnityのロードを実行し、失敗時は追跡から外す。
        /// </summary>
        /// <param name="request"> ロード対象と優先度。 </param>
        /// <param name="isDormant"> ルートObjectを眠らせておく場合はtrue。 </param>
        /// <param name="progress"> 進捗の通知先。 </param>
        /// <returns> ロード中の状態を保ったEntity。ロードに失敗した場合はnull。 </returns>
        private async Task<LoadEntity> RunSceneLoad(
            Movimento request,
            bool isDormant,
            IProgress<float> progress)
        {
            LoadEntity entity = _registry.StartLoading(request);
            NotifyStateChanged();

            // Unityの進捗をEntityと呼び出し側へ同じタイミングで反映する。
            CallbackProgress serviceProgress = new(
                value =>
                {
                    if (entity.ReportProgress(value)) { NotifyStateChanged(); }

                    progress?.Report(value);
                });

            bool isLoadSuccess;
            try
            {
                // Unityのロードは中断できない。途中で待つのをやめると、完了したSceneが誰にも片付けられずに残る。
                isLoadSuccess = await _loader.LoadSceneAsync(
                    request.SceneName,
                    isDormant,
                    serviceProgress,
                    CancellationToken.None);
            }
            catch
            {
                // 例外で未完了のEntityを追跡へ残さず、元の例外を維持する。
                _registry.Remove(request.SceneName);
                NotifyStateChanged();
                throw;
            }

            if (isLoadSuccess) { return entity; }

            // Unityが失敗を返した場合も、未完了のEntityを追跡へ残さない。
            _registry.Remove(request.SceneName);
            NotifyStateChanged();
            return null;
        }

        /// <summary>
        ///     Unityのアンロードを実行し、結果に合わせて追跡とActive Sceneを同期する。
        /// </summary>
        /// <param name="sceneName"> シーン名。 </param>
        /// <param name="progress"> 進捗の通知先。 </param>
        /// <returns> アンロードに成功した場合はtrue。 </returns>
        private async Task<bool> RunSceneUnload(string sceneName, IProgress<float> progress)
        {
            // Unityにだけ存在するSceneも、アンロード中の状態を通知できるよう追跡する。
            if (!_registry.TryGet(sceneName, out LoadEntity entity))
            {
                entity = _registry.RegisterLoaded(new Movimento(sceneName));
            }

            entity.StartUnloading();
            NotifyStateChanged();

            CallbackProgress serviceProgress = new(
                value =>
                {
                    if (entity.ReportProgress(value)) { NotifyStateChanged(); }

                    progress?.Report(value);
                });

            bool isUnloadSuccess = false;
            try
            {
                isUnloadSuccess = await _loader.UnloadSceneAsync(
                    sceneName,
                    serviceProgress,
                    CancellationToken.None);
            }
            finally
            {
                // 失敗しても例外でも、アンロード中のまま残さずUnityの実状態へ合わせる。
                if (!isUnloadSuccess && _loader.TryGetLoadedScene(sceneName, out _)) { entity.CompleteLoading(); }
                else { _registry.Remove(sceneName); }

                NotifyStateChanged();
            }

            if (!isUnloadSuccess) { return false; }

            // Active Sceneを失った場合は、残る完了済みSceneから次候補を選ぶ。
            if (string.Equals(
                sceneName,
                _registry.ActiveSceneName,
                StringComparison.Ordinal))
            {
                if (_registry.TryGetHighestPriorityLoaded(out LoadEntity nextActive))
                {
                    TrySetActiveScene(nextActive.Name);
                }
                else if (_registry.ClearActiveScene()) { NotifyStateChanged(); }
            }

            return true;
        }

        /// <summary>
        ///     複数処理の完了を待ちながら平均進捗を通知する。
        /// </summary>
        /// <param name="tasks"> 待機する処理。 </param>
        /// <param name="progresses"> Sceneごとの進捗。 </param>
        /// <param name="progress"> 平均進捗の通知先。 </param>
        /// <param name="token"> 処理を中断するトークン。 </param>
        /// <returns> 待機処理を表すTask。 </returns>
        private static async Task WaitForAll(
            Task<bool>[] tasks,
            float[] progresses,
            IProgress<float> progress,
            CancellationToken token)
        {
            // キャンセル要求が届くまで、全Taskの完了と平均進捗をフレーム単位で監視する。
            while (!token.IsCancellationRequested)
            {
                // 各Sceneの最新進捗から呼び出し側へ通知する平均値を求める。
                float totalProgress = 0f;
                for (int i = 0; i < progresses.Length; i++) { totalProgress += progresses[i]; }

                float averageProgress = totalProgress / progresses.Length;
                progress?.Report(averageProgress);

                // faultedやcanceledも含め、全Taskが終端状態へ到達したかを確認する。
                bool allDone = true;
                for (int i = 0; i < tasks.Length; i++)
                {
                    if (!tasks[i].IsCompleted)
                    {
                        allDone = false;
                        break;
                    }
                }

                if (allDone) { break; }

                // 毎フレームの待機へ同じトークンを渡し、キャンセルを遅延させない。
                await Awaitable.NextFrameAsync(token);
            }

            // ループ条件で検出したキャンセルを成功完了として扱わず、呼び出し側へ伝播する。
            token.ThrowIfCancellationRequested();

            // 個別Taskの結果を取り出す前に、集約進捗の完了値を保証する。
            progress?.Report(1f);
        }

        /// <summary>
        ///     Scene Load Requestが有効か検証する。
        /// </summary>
        /// <param name="request"> 検証するRequest。 </param>
        /// <param name="parameterName"> 例外へ設定する引数名。 </param>
        private static void ValidateRequest(
            Movimento request,
            string parameterName)
        {
            // Requestの既定値では対象を識別できないため、状態変更前に拒否する。
            if (string.IsNullOrWhiteSpace(request.SceneName))
            {
                throw new ArgumentException(
                    "シーン名を指定してください。",
                    parameterName);
            }
        }

        /// <summary>
        ///     Scene Load Request一覧が有効か検証する。
        /// </summary>
        /// <param name="requests"> 検証するRequest一覧。 </param>
        /// <param name="parameterName"> 例外へ設定する引数名。 </param>
        private static void ValidateRequests(
            Movimento[] requests,
            string parameterName)
        {
            // nullの一覧は空配列と区別し、呼び出し契約違反として通知する。
            if (requests == null) { throw new ArgumentNullException(parameterName); }

            // 処理対象が無い呼び出しを成功として扱わない。
            if (requests.Length == 0)
            {
                throw new ArgumentException(
                    "ロード対象を1件以上指定してください。",
                    parameterName);
            }

            // 一部だけ処理を開始しないよう、全Requestを開始前に検証する。
            for (int i = 0; i < requests.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(requests[i].SceneName))
                {
                    throw new ArgumentException(
                        $"インデックス{i}のシーン名がnullまたは空です。",
                        parameterName);
                }
            }
        }

        /// <summary>
        ///     Scene名一覧が有効か検証する。
        /// </summary>
        /// <param name="sceneNames"> 検証するScene名一覧。 </param>
        /// <param name="parameterName"> 例外へ設定する引数名。 </param>
        private static void ValidateSceneNames(
            IReadOnlyList<string> sceneNames,
            string parameterName)
        {
            // nullの一覧は空配列と区別し、呼び出し契約違反として通知する。
            if (sceneNames == null) { throw new ArgumentNullException(parameterName); }

            // 処理対象が無い呼び出しを成功として扱わない。
            if (sceneNames.Count == 0)
            {
                throw new ArgumentException(
                    "シーン名を1件以上指定してください。",
                    parameterName);
            }

            // 一部だけ処理を開始しないよう、全Scene名を開始前に検証する。
            for (int i = 0; i < sceneNames.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(sceneNames[i]))
                {
                    throw new ArgumentException(
                        $"インデックス{i}のシーン名がnullまたは空です。",
                        parameterName);
                }
            }
        }

        /// <summary>
        ///     Scene Load状態の変更を購読者へ通知する。
        /// </summary>
        private void NotifyStateChanged()
        {
            OnStateChanged?.Invoke();
        }

        #endregion
    }
}
