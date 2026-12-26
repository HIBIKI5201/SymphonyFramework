using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using SymphonyFramework.SuiteModule;

namespace SymphonyFramework.AttaccaModule
{
    /// <summary>
    ///     シーンの切り替えの順序と、失敗したときの巻き戻しを実行する。
    /// </summary>
    internal sealed class CrossLoadService
    {
        #region 外部向けAPI

        /// <summary>
        ///     追跡状態とシーン操作の実行手段を指定して生成する。
        /// </summary>
        /// <param name="registry"> シーンの追跡状態。 </param>
        /// <param name="loadService"> 1シーン単位の処理。 </param>
        /// <param name="loader"> Unity Scene操作の契約。 </param>
        /// <param name="suiteRegistry"> Suiteの追跡状態と、シーンごとの保持元。 </param>
        /// <param name="suiteService"> Suite単位の処理。 </param>
        /// <exception cref="ArgumentNullException"> いずれかの引数がnullの場合。 </exception>
        internal CrossLoadService(
            LoadRegistry registry,
            LoadService loadService,
            ILoader loader,
            SuiteRegistry suiteRegistry,
            SuiteService suiteService)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _loadService = loadService ?? throw new ArgumentNullException(nameof(loadService));
            _loader = loader ?? throw new ArgumentNullException(nameof(loader));
            _suiteRegistry = suiteRegistry ?? throw new ArgumentNullException(nameof(suiteRegistry));
            _suiteService = suiteService ?? throw new ArgumentNullException(nameof(suiteService));
        }

        /// <summary> 切り替えの開始、段階、進捗、終了のいずれかが変わったときに発行する。 </summary>
        internal event Action OnStateChanged;

        /// <summary> 切り替えが進行中かどうか。 </summary>
        internal bool IsRunning => _current != null;

        /// <summary> 進行中の切り替え。無い場合はnull。 </summary>
        internal CrossLoadEntity Current => _current;

        /// <summary>
        ///     進行中の切り替えの対象か判定する。
        /// </summary>
        /// <param name="sceneName"> 判定するシーン名。 </param>
        /// <returns> 前後どちらかのシーンの場合はtrue。 </returns>
        internal bool IsTarget(string sceneName) => _current != null && _current.Contains(sceneName);

        /// <summary>
        ///     指定した順序で、切り替えを最後まで行う。
        /// </summary>
        /// <param name="from"> 前の対象。 </param>
        /// <param name="to"> 次の対象。 </param>
        /// <param name="order"> アンロードとロードの順序。 </param>
        /// <param name="progress"> 次のシーンのロード進捗の通知先。 </param>
        /// <param name="token"> 切り替えを取りやめるトークン。 </param>
        /// <returns> 次のシーンへ替わり、前のシーンをアンロードできた場合はtrue。 </returns>
        /// <exception cref="InvalidOperationException"> 別の切り替えが進行中、または対象が処理中の場合。 </exception>
        /// <exception cref="SuitePlanException"> 次のSuiteの依存グラフを解決できない場合。 </exception>
        /// <exception cref="InitializationException"> 次のシーンの初期化に失敗した場合。 </exception>
        internal async Task<bool> CrossLoad(
            CrossLoadTarget from,
            CrossLoadTarget to,
            CrossLoadOrderEnum order,
            IProgress<float> progress,
            CancellationToken token)
        {
            CrossLoadEntity entity = Begin(from, to, order, false, token);
            try
            {
                switch (order)
                {
                    case CrossLoadOrderEnum.UnloadFirst:
                        return await RunUnloadFirst(entity, progress);

                    case CrossLoadOrderEnum.Parallel:
                        return await RunParallel(entity, progress);

                    default:
                        if (!await RunPrepare(entity, progress, token)) { return false; }

                        await RunEnter(entity);
                        return await RunComplete(entity);
                }
            }
            finally
            {
                End();
            }
        }

        /// <summary>
        ///     次のシーンを用意し、入れ替えの合図を待つ状態で止める。
        /// </summary>
        /// <param name="from"> 前の対象。 </param>
        /// <param name="to"> 次の対象。 </param>
        /// <param name="order"> LoadFirstかOverlap。 </param>
        /// <param name="progress"> 次のシーンのロード進捗の通知先。 </param>
        /// <param name="token"> 用意を取りやめるトークン。 </param>
        /// <returns> 用意できた場合はtrue。ロードの失敗と、Cancelによる取り消しではfalse。 </returns>
        /// <exception cref="InvalidOperationException"> 別の切り替えが進行中、または対象が処理中の場合。 </exception>
        /// <exception cref="SuitePlanException"> 次のSuiteの依存グラフを解決できない場合。 </exception>
        internal async Task<bool> Prepare(
            CrossLoadTarget from,
            CrossLoadTarget to,
            CrossLoadOrderEnum order,
            IProgress<float> progress,
            CancellationToken token)
        {
            CrossLoadEntity entity = Begin(from, to, order, true, token);
            bool isPrepared = false;
            try
            {
                if (!await RunPrepare(entity, progress, token)) { return false; }

                if (entity.IsCancelRequested)
                {
                    ChangeState(entity, StrettoStateEnum.Canceling);
                    await DiscardNext(entity);
                    return false;
                }

                isPrepared = true;
                ChangeState(entity, StrettoStateEnum.Ready);
                return true;
            }
            finally
            {
                if (!isPrepared) { End(); }
            }
        }

        /// <summary>
        ///     用意した次のシーンへ入れ替える。
        /// </summary>
        /// <returns> 次のシーンへ替わった場合はtrue。 </returns>
        /// <exception cref="InvalidOperationException"> 用意が済んだ切り替えが無い場合。 </exception>
        /// <exception cref="InitializationException"> 次のシーンの初期化に失敗した場合。 </exception>
        internal async Task<bool> Enter()
        {
            CrossLoadEntity entity = GetStaged();
            if (entity.State == StrettoStateEnum.Entered) { return true; }

            EnsureState(entity, StrettoStateEnum.Ready);
            await EnterStaged(entity);
            return true;
        }

        /// <summary>
        ///     まだなら次のシーンへ入れ替え、前のシーンをアンロードして切り替えを終える。
        /// </summary>
        /// <returns> 前のシーンをアンロードできた場合はtrue。 </returns>
        /// <exception cref="InvalidOperationException"> 用意が済んだ切り替えが無い場合。 </exception>
        /// <exception cref="InitializationException"> 次のシーンの初期化に失敗した場合。 </exception>
        internal async Task<bool> Complete()
        {
            CrossLoadEntity entity = GetStaged();
            if (entity.State != StrettoStateEnum.Entered)
            {
                EnsureState(entity, StrettoStateEnum.Ready);
                await EnterStaged(entity);
            }

            try
            {
                return await RunComplete(entity);
            }
            finally
            {
                End();
            }
        }

        /// <summary>
        ///     切り替えを取り消し、次のシーンを片付けて前のシーンを続ける。
        /// </summary>
        /// <returns> 次のシーンを残さず片付けた場合はtrue。 </returns>
        /// <exception cref="InvalidOperationException"> 取り消せる切り替えが無い場合。 </exception>
        internal async Task<bool> Cancel()
        {
            CrossLoadEntity entity = GetStaged();
            if (entity.State == StrettoStateEnum.Preparing)
            {
                // Unityのロードは中断できないため、用意の側に片付けまで任せて終わりを待つ。
                entity.RequestCancel();
                await _ended.Task;
                return !HasAnyLoaded(entity.AddedSceneNames);
            }

            if (entity.State != StrettoStateEnum.Entered) { EnsureState(entity, StrettoStateEnum.Ready); }

            ChangeState(entity, StrettoStateEnum.Canceling);
            try
            {
                return await Rollback(entity);
            }
            finally
            {
                End();
            }
        }

        #endregion

        #region 内部処理

        private readonly LoadRegistry _registry;
        private readonly LoadService _loadService;
        private readonly ILoader _loader;
        private readonly SuiteRegistry _suiteRegistry;
        private readonly SuiteService _suiteService;

        private CrossLoadEntity _current;
        private TaskCompletionSource<bool> _ended;

        /// <summary>
        ///     始められる状態か検証し、対象のシーンを確定して切り替えを始める。
        /// </summary>
        /// <param name="from"> 前の対象。 </param>
        /// <param name="to"> 次の対象。 </param>
        /// <param name="order"> アンロードとロードの順序。 </param>
        /// <param name="isStaged"> 利用側が段階ごとに進める場合はtrue。 </param>
        /// <param name="token"> 開始前に確認するトークン。 </param>
        /// <returns> 始めた切り替え。 </returns>
        private CrossLoadEntity Begin(
            CrossLoadTarget from,
            CrossLoadTarget to,
            CrossLoadOrderEnum order,
            bool isStaged,
            CancellationToken token)
        {
            // 状態を変える前に、同時に進められない要求とキャンセル済みの要求を退ける。
            if (IsRunning)
            {
                throw new InvalidOperationException(
                    "別のシーンの切り替えが進行中です。完了後に呼び出してください。");
            }

            // 先に消す順序で前のシーンを失わないよう、Suiteの依存の異常もここで見つける。
            SuiteLoadEntity nextSuite = to.IsSuite
                ? _suiteService.GetOrCreatePlan(to.SuiteName, to.AssetInstanceId, to.Entries)
                : null;
            SuiteLoadEntity previousSuite = null;
            if (from.IsSuite)
            {
                _suiteService.TryGetIdle(from.SuiteName, from.AssetInstanceId, out previousSuite);
            }

            List<Movimento> toScenes = CollectScenes(to, nextSuite);
            List<string> fromSceneNames = new();
            foreach (Movimento scene in CollectScenes(from, previousSuite)) { fromSceneNames.Add(scene.SceneName); }

            foreach (string sceneName in fromSceneNames) { EnsureNotInTransition(sceneName); }

            foreach (Movimento scene in toScenes) { EnsureNotInTransition(scene.SceneName); }

            token.ThrowIfCancellationRequested();

            HashSet<string> toSceneNames = new(StringComparer.Ordinal);
            List<string> addedSceneNames = new();
            foreach (Movimento scene in toScenes)
            {
                toSceneNames.Add(scene.SceneName);
                if (!IsLoaded(scene.SceneName)) { addedSceneNames.Add(scene.SceneName); }
            }

            // 前後の両方にあるシーンと、他に持ち主がいるシーンは、消さず、眠らせない。
            IReadOnlyList<string> releasedSceneNames = previousSuite != null
                ? _suiteService.GetReleasedSceneNames(previousSuite)
                : fromSceneNames;
            List<string> removedSceneNames = new();
            foreach (string sceneName in releasedSceneNames)
            {
                if (toSceneNames.Contains(sceneName))
                {
                    if (previousSuite != null) { _suiteRegistry.AddTemporaryHold(sceneName); }

                    continue;
                }

                removedSceneNames.Add(sceneName);
            }

            bool isNextAlreadyLoaded = nextSuite != null
                ? nextSuite.State == SuiteLoadStateEnum.Complete
                : addedSceneNames.Count == 0;

            _current = new CrossLoadEntity(
                order,
                isStaged,
                _registry.ActiveSceneName,
                previousSuite,
                nextSuite,
                fromSceneNames.AsReadOnly(),
                toScenes.AsReadOnly(),
                removedSceneNames.AsReadOnly(),
                addedSceneNames.AsReadOnly(),
                isNextAlreadyLoaded);
            _ended = new TaskCompletionSource<bool>();
            NotifyStateChanged();
            return _current;
        }

        /// <summary>
        ///     切り替えを終え、終わりを待つ側へ知らせる。
        /// </summary>
        private void End()
        {
            TaskCompletionSource<bool> ended = _ended;

            // 待つ側が続けて次の切り替えを始められるよう、状態を空にしてから知らせる。
            _suiteRegistry.ClearTemporaryHolds();
            _current = null;
            _ended = null;
            NotifyStateChanged();
            ended?.TrySetResult(true);
        }

        /// <summary>
        ///     次のシーンをロードする。Overlapでは初期化まで進める。
        /// </summary>
        /// <param name="entity"> 進行中の切り替え。 </param>
        /// <param name="progress"> ロード進捗の通知先。 </param>
        /// <param name="token"> 用意を取りやめるトークン。 </param>
        /// <returns> 用意できた場合はtrue。falseの場合は片付けまで済んでいる。 </returns>
        private async Task<bool> RunPrepare(
            CrossLoadEntity entity,
            IProgress<float> progress,
            CancellationToken token)
        {
            bool isLoaded;
            try
            {
                isLoaded = await LoadNext(entity, progress);
                if (isLoaded && entity.Order == CrossLoadOrderEnum.Overlap) { await FinishNext(entity); }
            }
            catch
            {
                await DiscardNext(entity);
                throw;
            }

            if (!isLoaded)
            {
                await DiscardNext(entity);
                return false;
            }

            // Unityのロードは中断できないため、完了を待った後のここで確認する。
            if (token.IsCancellationRequested)
            {
                await DiscardNext(entity);
                token.ThrowIfCancellationRequested();
            }

            return true;
        }

        /// <summary>
        ///     用意が済んだ次のシーンへ入れ替える。
        /// </summary>
        /// <param name="entity"> 進行中の切り替え。 </param>
        /// <returns> 初期化の完了までを表すTask。 </returns>
        private async Task RunEnter(CrossLoadEntity entity)
        {
            ChangeState(entity, StrettoStateEnum.Entering);

            // Overlapでは両方が既に動いているため、Active Sceneだけを替える。
            if (entity.Order == CrossLoadOrderEnum.Overlap)
            {
                SelectActiveScene(entity);
                ChangeState(entity, StrettoStateEnum.Entered);
                return;
            }

            // 前のシーンのOnDisableで登録を外してから起こし、同じ型のサービスを入れ替えられるようにする。
            foreach (string sceneName in entity.RemovedSceneNames) { _loader.SleepScene(sceneName); }

            try
            {
                SelectActiveScene(entity);
                await FinishNext(entity);
            }
            catch
            {
                await Rollback(entity);
                throw;
            }

            ChangeState(entity, StrettoStateEnum.Entered);
        }

        /// <summary>
        ///     段階操作で入れ替え、失敗した場合は切り替えを終える。
        /// </summary>
        /// <param name="entity"> 進行中の切り替え。 </param>
        /// <returns> 初期化の完了までを表すTask。 </returns>
        private async Task EnterStaged(CrossLoadEntity entity)
        {
            try
            {
                await RunEnter(entity);
            }
            catch
            {
                End();
                throw;
            }
        }

        /// <summary>
        ///     入れ替えを終えた後に、前のシーンをアンロードする。
        /// </summary>
        /// <param name="entity"> 進行中の切り替え。 </param>
        /// <returns> アンロードに成功した場合はtrue。 </returns>
        private async Task<bool> RunComplete(CrossLoadEntity entity)
        {
            ChangeState(entity, StrettoStateEnum.Completing);
            bool isUnloaded = await UnloadPrevious(entity);

            // 以前の失敗で残ったつなぎのシーンは、次のシーンが動き始めたここで不要になる。
            await _loader.RemoveBridgeSceneAsync();
            return isUnloaded;
        }

        /// <summary>
        ///     前のシーンをアンロードしてから、次のシーンをロードする。
        /// </summary>
        /// <param name="entity"> 進行中の切り替え。 </param>
        /// <param name="progress"> ロード進捗の通知先。 </param>
        /// <returns> 切り替えに成功した場合はtrue。 </returns>
        private async Task<bool> RunUnloadFirst(CrossLoadEntity entity, IProgress<float> progress)
        {
            BridgeIfOnlyLoaded(entity.RemovedSceneNames);
            if (!await UnloadPrevious(entity))
            {
                // 前のシーンが残っているため、次のシーンへは進まずそのまま続ける。
                await _loader.RemoveBridgeSceneAsync();
                return false;
            }

            if (!await LoadNext(entity, progress))
            {
                await DiscardWithoutPrevious(entity);
                return false;
            }

            await EnterWithoutPrevious(entity);
            return true;
        }

        /// <summary>
        ///     前のシーンのアンロードと次のシーンのロードを同時に始める。
        /// </summary>
        /// <param name="entity"> 進行中の切り替え。 </param>
        /// <param name="progress"> ロード進捗の通知先。 </param>
        /// <returns> 切り替えに成功した場合はtrue。 </returns>
        private async Task<bool> RunParallel(CrossLoadEntity entity, IProgress<float> progress)
        {
            // 完了の順が決まらないため、先に眠らせて登録を外し、次のシーンの登録を必ず通す。
            BridgeIfOnlyLoaded(entity.RemovedSceneNames);
            foreach (string sceneName in entity.RemovedSceneNames) { _loader.SleepScene(sceneName); }

            Task<bool> unloading = UnloadPrevious(entity);
            Task<bool> loading = LoadNext(entity, progress);
            await Task.WhenAll(unloading, loading);
            bool isUnloaded = await unloading;

            if (!await loading)
            {
                // 両方に失敗した場合だけは前のシーンが残っているため、起こして続ける。
                if (!isUnloaded)
                {
                    foreach (string sceneName in entity.RemovedSceneNames) { _loader.WakeScene(sceneName); }

                    RestoreActiveScene(entity);
                }

                await DiscardWithoutPrevious(entity);
                return false;
            }

            await EnterWithoutPrevious(entity);
            return isUnloaded;
        }

        /// <summary>
        ///     戻る先が無い順序で、次のシーンを完了させてつなぎのシーンを片付ける。
        /// </summary>
        /// <param name="entity"> 進行中の切り替え。 </param>
        /// <returns> 完了処理を表すTask。 </returns>
        private async Task EnterWithoutPrevious(CrossLoadEntity entity)
        {
            ChangeState(entity, StrettoStateEnum.Entering);
            try
            {
                SelectActiveScene(entity);
                await FinishNext(entity);
            }
            catch
            {
                await DiscardWithoutPrevious(entity);
                throw;
            }

            await _loader.RemoveBridgeSceneAsync();
        }

        /// <summary>
        ///     前のシーンが無い状態で、次のシーンを片付ける。
        /// </summary>
        /// <param name="entity"> 進行中の切り替え。 </param>
        /// <returns> 片付けを表すTask。 </returns>
        private async Task DiscardWithoutPrevious(CrossLoadEntity entity)
        {
            // 片付けると1つも残らない場合に備え、つなぎのシーンを用意してから消す。
            if (!entity.IsNextAlreadyLoaded) { BridgeIfOnlyLoaded(entity.ToSceneNames); }

            await DiscardNext(entity);

            // 他のシーンが残っていれば、つなぎは要らない。
            if (1 < _loader.GetLoadedSceneNames().Count) { await _loader.RemoveBridgeSceneAsync(); }
        }

        /// <summary>
        ///     次のシーンを片付け、前のシーンを切り替え前の状態へ戻す。
        /// </summary>
        /// <param name="entity"> 進行中の切り替え。 </param>
        /// <returns> 次のシーンを残さず片付けた場合はtrue。 </returns>
        private async Task<bool> Rollback(CrossLoadEntity entity)
        {
            // 前のシーンを起こす前に次のシーンを眠らせ、登録を空けてから元の状態へ戻す。
            foreach (string sceneName in entity.AddedSceneNames) { _loader.SleepScene(sceneName); }

            foreach (string sceneName in entity.RemovedSceneNames) { _loader.WakeScene(sceneName); }

            RestoreActiveScene(entity);
            return await DiscardNext(entity);
        }

        /// <summary>
        ///     次の対象が未ロードの場合だけ、完了状態へ進めずにロードする。
        /// </summary>
        /// <param name="entity"> 進行中の切り替え。 </param>
        /// <param name="progress"> ロード進捗の通知先。 </param>
        /// <returns> 次の対象を使える場合はtrue。 </returns>
        private Task<bool> LoadNext(CrossLoadEntity entity, IProgress<float> progress)
        {
            CallbackProgress relay = new(value =>
            {
                if (entity.ReportProgress(value)) { NotifyStateChanged(); }

                progress?.Report(entity.Progress);
            });

            if (entity.IsNextAlreadyLoaded)
            {
                relay.Report(1f);
                return Task.FromResult(true);
            }

            return entity.NextSuite != null
                ? _suiteService.LoadHeldBlock(entity.NextSuite, relay)
                : _loadService.LoadHeldScene(
                    entity.ToScenes[0],
                    entity.Order == CrossLoadOrderEnum.LoadFirst,
                    relay);
        }

        /// <summary>
        ///     次の対象を起こし、この切り替えでロードしたシーンを初期化まで進める。
        /// </summary>
        /// <param name="entity"> 進行中の切り替え。 </param>
        /// <returns> 初期化の完了までを表すTask。 </returns>
        private async Task FinishNext(CrossLoadEntity entity)
        {
            if (entity.IsNextAlreadyLoaded)
            {
                // 以前の切り替えでアンロードに失敗し、眠ったまま残っている場合がある。
                foreach (string sceneName in entity.ToSceneNames) { _loader.WakeScene(sceneName); }

                return;
            }

            if (entity.NextSuite != null)
            {
                await _suiteService.FinishHeldBlock(entity.NextSuite, entity.AddedSceneNames);
                return;
            }

            await _loadService.FinishHeldScene(entity.ToScenes[0]);
        }

        /// <summary>
        ///     この切り替えでロードした次の対象を片付ける。
        /// </summary>
        /// <param name="entity"> 進行中の切り替え。 </param>
        /// <returns> 残さず片付けた場合はtrue。 </returns>
        private async Task<bool> DiscardNext(CrossLoadEntity entity)
        {
            // 切り替え前からあった対象は、利用側の所有物として残す。
            if (entity.IsNextAlreadyLoaded) { return true; }

            if (entity.NextSuite == null) { return await _loadService.UnloadScene(entity.ToSceneNames[0]); }

            // 前後のSuiteがどちらも手放した共通シーンを、持ち主のいないまま残さない。
            _suiteRegistry.ClearTemporaryHolds();
            return await _suiteService.UnloadBlock(
                entity.NextSuite.SuiteName,
                entity.NextSuite.AssetInstanceId,
                null,
                CancellationToken.None);
        }

        /// <summary>
        ///     前の対象をアンロードする。
        /// </summary>
        /// <param name="entity"> 進行中の切り替え。 </param>
        /// <returns> 消すシーンをすべてアンロードできた場合はtrue。 </returns>
        private async Task<bool> UnloadPrevious(CrossLoadEntity entity)
        {
            if (entity.PreviousSuite != null)
            {
                return await _suiteService.UnloadBlock(
                    entity.PreviousSuite.SuiteName,
                    entity.PreviousSuite.AssetInstanceId,
                    null,
                    CancellationToken.None);
            }

            foreach (string sceneName in entity.RemovedSceneNames)
            {
                if (!await _loadService.UnloadScene(sceneName)) { return false; }
            }

            return true;
        }

        /// <summary>
        ///     消すシーンがActiveだった場合は必ず、それ以外は優先度に従って次のシーンをActiveにする。
        /// </summary>
        /// <param name="entity"> 進行中の切り替え。 </param>
        private void SelectActiveScene(CrossLoadEntity entity)
        {
            // 同じ優先度なら、通常のロードと同じく後の段階のシーンを選ぶ。
            string candidate = null;
            int candidatePriority = int.MinValue;
            foreach (Movimento scene in entity.ToScenes)
            {
                int priority = _registry.TryGet(scene.SceneName, out LoadEntity loaded)
                    ? loaded.Priority
                    : scene.Priority;
                if (priority < candidatePriority) { continue; }

                candidate = scene.SceneName;
                candidatePriority = priority;
            }

            if (entity.IsRemoved(entity.PreviousActiveSceneName)
                || _registry.ActiveScenePriority <= candidatePriority)
            {
                _loadService.TrySetActiveScene(candidate);
            }
        }

        /// <summary>
        ///     切り替え前のActive Sceneへ戻す。
        /// </summary>
        /// <param name="entity"> 進行中の切り替え。 </param>
        private void RestoreActiveScene(CrossLoadEntity entity)
        {
            if (!string.IsNullOrEmpty(entity.PreviousActiveSceneName))
            {
                _loadService.TrySetActiveScene(entity.PreviousActiveSceneName);
            }
        }

        /// <summary>
        ///     消すシーンしか残っていない場合に、つなぎのシーンを用意する。
        /// </summary>
        /// <param name="sceneNames"> これから消すシーン名。 </param>
        private void BridgeIfOnlyLoaded(IReadOnlyList<string> sceneNames)
        {
            HashSet<string> unloading = new(sceneNames, StringComparer.Ordinal);
            IReadOnlyList<string> loadedSceneNames = _loader.GetLoadedSceneNames();
            for (int i = 0; i < loadedSceneNames.Count; i++)
            {
                if (!unloading.Contains(loadedSceneNames[i])) { return; }
            }

            // Unityは最後の1シーンをアンロードできない。
            if (0 < loadedSceneNames.Count) { _loader.CreateBridgeScene(); }
        }

        /// <summary>
        ///     対象に含まれるシーンを集める。
        /// </summary>
        /// <param name="target"> 前か次の対象。 </param>
        /// <param name="suite"> 対象がSuiteの場合の実行計画。未追跡の場合はnull。 </param>
        /// <returns> シーンと優先度。Suiteの場合は依存順。 </returns>
        private static List<Movimento> CollectScenes(CrossLoadTarget target, SuiteLoadEntity suite)
        {
            List<Movimento> scenes = new();
            if (!target.IsSuite)
            {
                scenes.Add(target.Movimento);
                return scenes;
            }

            if (suite == null) { return scenes; }

            foreach (IReadOnlyList<string> layer in suite.Layers)
            {
                foreach (string sceneName in layer)
                {
                    scenes.Add(new Movimento(sceneName, suite.GetPriority(sceneName)));
                }
            }

            return scenes;
        }

        /// <summary>
        ///     Unityでロード済みか判定する。
        /// </summary>
        /// <param name="sceneName"> 判定するシーン名。 </param>
        /// <returns> ロード済みの場合はtrue。 </returns>
        private bool IsLoaded(string sceneName) => _loadService.TryGetLoadedScene(sceneName, out _);

        /// <summary>
        ///     1つでもロード済みのシーンがあるか判定する。
        /// </summary>
        /// <param name="sceneNames"> 判定するシーン名。 </param>
        /// <returns> ある場合はtrue。 </returns>
        private bool HasAnyLoaded(IReadOnlyList<string> sceneNames)
        {
            for (int i = 0; i < sceneNames.Count; i++)
            {
                if (IsLoaded(sceneNames[i])) { return true; }
            }

            return false;
        }

        /// <summary>
        ///     対象のシーンが、他の処理でロード中またはアンロード中でないことを確かめる。
        /// </summary>
        /// <param name="sceneName"> 確かめるシーン名。 </param>
        /// <exception cref="InvalidOperationException"> 処理中の場合。 </exception>
        private void EnsureNotInTransition(string sceneName)
        {
            if (!_registry.TryGet(sceneName, out LoadEntity entity)
                || entity.State == LoadStateEnum.Complete)
            {
                return;
            }

            throw new InvalidOperationException(
                $"{sceneName} はロード中またはアンロード中のため切り替えられません。完了後に呼び出してください。");
        }

        /// <summary>
        ///     段階操作で進めている切り替えを取得する。
        /// </summary>
        /// <returns> 進行中の切り替え。 </returns>
        /// <exception cref="InvalidOperationException"> 段階操作の切り替えが無い場合。 </exception>
        private CrossLoadEntity GetStaged()
        {
            if (_current != null && _current.IsStaged) { return _current; }

            throw new InvalidOperationException(
                "段階を分けた切り替えが始まっていません。先にPrepareCrossLoadAsyncを呼び出してください。");
        }

        /// <summary>
        ///     切り替えが指定した段階にあることを確かめる。
        /// </summary>
        /// <param name="entity"> 進行中の切り替え。 </param>
        /// <param name="expected"> 必要な段階。 </param>
        /// <exception cref="InvalidOperationException"> 別の段階にある場合。 </exception>
        private static void EnsureState(CrossLoadEntity entity, StrettoStateEnum expected)
        {
            if (entity.State == expected) { return; }

            throw new InvalidOperationException(
                $"シーンの切り替えが {entity.State} のため操作できません。進行中の処理の完了後に呼び出してください。");
        }

        /// <summary>
        ///     切り替えの段階を進めて通知する。
        /// </summary>
        /// <param name="entity"> 進行中の切り替え。 </param>
        /// <param name="state"> 次の段階。 </param>
        private void ChangeState(CrossLoadEntity entity, StrettoStateEnum state)
        {
            entity.ChangeState(state);
            NotifyStateChanged();
        }

        /// <summary>
        ///     切り替えの変化を購読者へ通知する。
        /// </summary>
        private void NotifyStateChanged() => OnStateChanged?.Invoke();

        #endregion
    }
}
