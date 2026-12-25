using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using SymphonyFramework.AttaccaModule;

namespace SymphonyFramework.SuiteModule
{
    /// <summary>
    ///     Suiteのロードとアンロードの手順、および保持規則を実行する。
    /// </summary>
    internal sealed class SuiteService
    {
        #region 外部向けAPI

        /// <summary>
        ///     追跡状態とシーン操作の実行手段を指定して生成する。
        /// </summary>
        /// <param name="registry"> ブロックとシーン保持の追跡状態。 </param>
        /// <param name="loader"> シーン操作の実行手段。 </param>
        /// <exception cref="ArgumentNullException"> registryまたはloaderがnullの場合。 </exception>
        internal SuiteService(SuiteRegistry registry, IBlockLoader loader)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _loader = loader ?? throw new ArgumentNullException(nameof(loader));
        }

        /// <summary> 追跡状態が変化したときに発行する。 </summary>
        internal event Action OnStateChanged;

        /// <summary>
        ///     ブロックの全シーンを依存順にロードする。
        /// </summary>
        /// <param name="suiteName"> ブロック名。 </param>
        /// <param name="assetInstanceId"> 由来するアセットの識別番号。 </param>
        /// <param name="entries"> ブロックが持つエントリ一覧。 </param>
        /// <param name="progress"> ブロック全体の進捗の通知先。 </param>
        /// <param name="token"> 処理を中断するトークン。 </param>
        /// <returns> 全シーンをロードできた場合はtrue。 </returns>
        /// <exception cref="SuitePlanException"> 依存グラフを解決できない場合。 </exception>
        /// <exception cref="InvalidOperationException"> 同名の別アセットが追跡中、またはアンロード中の場合。 </exception>
        internal async Task<bool> LoadBlock(
            string suiteName,
            ulong assetInstanceId,
            IReadOnlyList<SuiteEntry> entries,
            IProgress<float> progress,
            CancellationToken token)
        {
            // 追跡済みのブロックは、実行中の処理と確定済みの状態を分けて扱う。
            if (_registry.TryGet(suiteName, out SuiteLoadEntity tracked))
            {
                EnsureSameAsset(tracked, suiteName, assetInstanceId);

                if (_pendingUnloads.ContainsKey(suiteName))
                {
                    throw new InvalidOperationException(
                        $"Suite {suiteName} はアンロード中のためロードできません。"
                        + " アンロード完了後に呼び出してください。");
                }

                if (_pendingLoads.TryGetValue(suiteName, out Task<bool> inFlightLoad))
                {
                    return await WaitShared(inFlightLoad, token);
                }

                if (tracked.State == SuiteLoadStateEnum.Complete)
                {
                    progress?.Report(1f);
                    return true;
                }

                // 失敗して停止している場合は、ロード済みの層を飛ばして同じEntityで再試行する。
                return await RunLoad(tracked, progress, token);
            }

            SuiteLoadEntity entity = CreateEntity(suiteName, assetInstanceId, entries);
            _registry.Register(entity);
            entity.BeginLoading();
            NotifyStateChanged();

            return await RunLoad(entity, progress, token);
        }

        /// <summary>
        ///     ブロックの保持を解き、保持が残らないシーンだけをアンロードする。
        /// </summary>
        /// <param name="suiteName"> ブロック名。 </param>
        /// <param name="assetInstanceId"> 由来するアセットの識別番号。 </param>
        /// <param name="progress"> ブロック全体の進捗の通知先。 </param>
        /// <param name="token"> 処理を中断するトークン。 </param>
        /// <returns> アンロードが必要なシーンをすべて処理できた場合はtrue。 </returns>
        /// <exception cref="InvalidOperationException"> 同名の別アセットが追跡中、またはロード中の場合。 </exception>
        internal async Task<bool> UnloadBlock(
            string suiteName,
            ulong assetInstanceId,
            IProgress<float> progress,
            CancellationToken token)
        {
            // 追跡していないブロックは、既に片付いているものとして成功で返す。
            if (!_registry.TryGet(suiteName, out SuiteLoadEntity entity))
            {
                progress?.Report(1f);
                return true;
            }

            EnsureSameAsset(entity, suiteName, assetInstanceId);

            if (_pendingLoads.ContainsKey(suiteName))
            {
                throw new InvalidOperationException(
                    $"Suite {suiteName} はロード中のためアンロードできません。"
                    + " ロード完了後に呼び出してください。");
            }

            if (_pendingUnloads.TryGetValue(suiteName, out Task<bool> inFlightUnload))
            {
                return await WaitShared(inFlightUnload, token);
            }

            return await RunUnload(entity, progress, token);
        }

        /// <summary>
        ///     切り替えを始められる状態か検証し、ブロックの実行計画を返す。
        /// </summary>
        /// <param name="suiteName"> ブロック名。 </param>
        /// <param name="assetInstanceId"> 由来するアセットの識別番号。 </param>
        /// <param name="entries"> ブロックが持つエントリ一覧。 </param>
        /// <returns> 追跡中ならそのブロック、未追跡なら登録前の実行計画。 </returns>
        /// <exception cref="SuitePlanException"> 依存グラフを解決できない場合。 </exception>
        /// <exception cref="InvalidOperationException"> 同名の別アセットが追跡中、または処理中の場合。 </exception>
        internal SuiteLoadEntity GetOrCreatePlan(
            string suiteName,
            ulong assetInstanceId,
            IReadOnlyList<SuiteEntry> entries)
        {
            return TryGetIdle(suiteName, assetInstanceId, out SuiteLoadEntity tracked)
                ? tracked
                : CreateEntity(suiteName, assetInstanceId, entries);
        }

        /// <summary>
        ///     処理中でないことを検証し、追跡中のブロックを取得する。
        /// </summary>
        /// <param name="suiteName"> ブロック名。 </param>
        /// <param name="assetInstanceId"> 由来するアセットの識別番号。 </param>
        /// <param name="entity"> 追跡中のブロック。 </param>
        /// <returns> 追跡中の場合はtrue。 </returns>
        /// <exception cref="InvalidOperationException"> 同名の別アセットが追跡中、または処理中の場合。 </exception>
        internal bool TryGetIdle(string suiteName, ulong assetInstanceId, out SuiteLoadEntity entity)
        {
            if (!_registry.TryGet(suiteName, out entity)) { return false; }

            EnsureSameAsset(entity, suiteName, assetInstanceId);
            if (_pendingLoads.ContainsKey(suiteName) || _pendingUnloads.ContainsKey(suiteName))
            {
                throw new InvalidOperationException(
                    $"Suite {suiteName} はロード中またはアンロード中のため切り替えられません。完了後に呼び出してください。");
            }

            return true;
        }

        /// <summary>
        ///     ブロックを片付けたときに、実際に消えるシーンを求める。
        /// </summary>
        /// <param name="entity"> 追跡中のブロック。 </param>
        /// <returns> 消えるシーン名。依存順。 </returns>
        internal IReadOnlyList<string> GetReleasedSceneNames(SuiteLoadEntity entity)
        {
            List<string> sceneNames = new();
            foreach (IReadOnlyList<string> layer in entity.Layers)
            {
                foreach (string sceneName in layer)
                {
                    if (_registry.IsHeldOnlyBy(sceneName, entity.SuiteName)
                        && !_registry.IsExternallyHeld(sceneName)
                        && !entity.IsPersistent(sceneName)
                        && _loader.IsSceneLoaded(sceneName))
                    {
                        sceneNames.Add(sceneName);
                    }
                }
            }

            return sceneNames;
        }

        /// <summary>
        ///     ブロックの全シーンを依存順に眠らせてロードし、完了状態へ進めずに止める。
        /// </summary>
        /// <param name="entity"> <see cref="GetOrCreatePlan" /> が返したブロック。 </param>
        /// <param name="progress"> ブロック全体の進捗の通知先。 </param>
        /// <returns> 全シーンをロードできた場合はtrue。 </returns>
        /// <remarks>
        ///     Unityのロードは中断できないため、トークンを受け取らない。
        ///     成功後は <see cref="FinishHeldBlock" /> で完了させるか、<see cref="UnloadBlock" /> で片付ける。
        /// </remarks>
        internal async Task<bool> LoadHeldBlock(SuiteLoadEntity entity, IProgress<float> progress)
        {
            if (!_registry.TryGet(entity.SuiteName, out _)) { _registry.Register(entity); }

            // 途中で失敗して片付けるときに利用側のシーンを消さないよう、全段階の持ち主を先に記録する。
            foreach (IReadOnlyList<string> layer in entity.Layers)
            {
                foreach (string sceneName in layer)
                {
                    if (!_registry.IsHeldByAnyBlock(sceneName) && _loader.IsSceneLoaded(sceneName))
                    {
                        _registry.MarkExternallyHeld(sceneName);
                    }

                    _registry.AddHolder(sceneName, entity.SuiteName);
                }
            }

            entity.BeginLoading();
            NotifyStateChanged();

            int completedSceneCount = 0;
            foreach (IReadOnlyList<string> layer in entity.Layers)
            {
                List<Movimento> requests = new(layer.Count);
                foreach (string sceneName in layer)
                {
                    if (!_loader.IsSceneLoaded(sceneName))
                    {
                        requests.Add(new Movimento(sceneName, entity.GetPriority(sceneName)));
                    }
                }

                if (0 < requests.Count)
                {
                    int layerBaseCount = completedSceneCount;
                    IProgress<float> layerProgress = new BlockProgress(
                        value => ReportBlockProgress(
                            entity,
                            progress,
                            layerBaseCount + (value * requests.Count),
                            entity.SceneCount));
                    if (!await _loader.LoadHeldScenesAsync(requests, layerProgress))
                    {
                        NotifyStateChanged();
                        return false;
                    }
                }

                completedSceneCount += layer.Count;
                ReportBlockProgress(entity, progress, completedSceneCount, entity.SceneCount);
            }

            return true;
        }

        /// <summary>
        ///     止めておいたブロックを、依存の段階順に起こして初期化する。
        /// </summary>
        /// <param name="entity"> <see cref="LoadHeldBlock" /> へ渡したブロック。 </param>
        /// <param name="heldSceneNames"> <see cref="LoadHeldBlock" /> がロードしたシーン名。 </param>
        /// <returns> 初期化の完了までを表すTask。 </returns>
        internal async Task FinishHeldBlock(
            SuiteLoadEntity entity,
            IReadOnlyCollection<string> heldSceneNames)
        {
            HashSet<string> held = new(heldSceneNames, StringComparer.Ordinal);
            foreach (IReadOnlyList<string> layer in entity.Layers)
            {
                List<Movimento> requests = new(layer.Count);
                foreach (string sceneName in layer)
                {
                    if (held.Contains(sceneName))
                    {
                        requests.Add(new Movimento(sceneName, entity.GetPriority(sceneName)));
                        continue;
                    }

                    // 以前の切り替えでアンロードに失敗し、眠ったまま残っている場合がある。
                    _loader.WakeScene(sceneName);
                }

                // 先の段階の初期化が終わってから、それに依存する段階を起こす。
                if (0 < requests.Count) { await _loader.FinishHeldScenesAsync(requests); }
            }

            entity.CompleteLoading();
            NotifyStateChanged();
        }

        #endregion

        #region 内部処理

        private readonly SuiteRegistry _registry;
        private readonly IBlockLoader _loader;

        private readonly Dictionary<string, Task<bool>> _pendingLoads =
            new(StringComparer.Ordinal);

        private readonly Dictionary<string, Task<bool>> _pendingUnloads =
            new(StringComparer.Ordinal);

        /// <summary>
        ///     エントリ一覧を検証し、未追跡のブロックの実行計画を作る。
        /// </summary>
        /// <param name="suiteName"> ブロック名。 </param>
        /// <param name="assetInstanceId"> 由来するアセットの識別番号。 </param>
        /// <param name="entries"> ブロックが持つエントリ一覧。 </param>
        /// <returns> 登録前のブロック。 </returns>
        /// <exception cref="SuitePlanException"> 依存グラフを解決できない場合。 </exception>
        private static SuiteLoadEntity CreateEntity(
            string suiteName,
            ulong assetInstanceId,
            IReadOnlyList<SuiteEntry> entries)
        {
            // 依存グラフの異常はアセットの記述誤りであり、部分的な実行層で走らせない。
            if (!SuiteEntryReader.TryCreateLayers(
                    entries,
                    out IReadOnlyList<IReadOnlyList<string>> layers,
                    out IReadOnlyList<string> errorDescriptions))
            {
                throw new SuitePlanException(suiteName, errorDescriptions);
            }

            return new SuiteLoadEntity(
                suiteName,
                assetInstanceId,
                layers,
                SuiteEntryReader.ReadPriorities(entries),
                SuiteEntryReader.ReadPersistentSceneNames(entries));
        }

        /// <summary>
        ///     ロード処理を実行中として登録し、完了後に解除する。
        /// </summary>
        /// <param name="entity"> 対象のブロック。 </param>
        /// <param name="progress"> ブロック全体の進捗の通知先。 </param>
        /// <param name="token"> 処理を中断するトークン。 </param>
        /// <returns> 全シーンをロードできた場合はtrue。 </returns>
        private async Task<bool> RunLoad(
            SuiteLoadEntity entity,
            IProgress<float> progress,
            CancellationToken token)
        {
            Task<bool> executing = ExecuteLoad(entity, progress, token);
            _pendingLoads[entity.SuiteName] = executing;

            try
            {
                return await executing;
            }
            finally
            {
                if (_pendingLoads.TryGetValue(entity.SuiteName, out Task<bool> current)
                    && current == executing)
                {
                    _pendingLoads.Remove(entity.SuiteName);
                }
            }
        }

        /// <summary>
        ///     ブロックの全シーンを依存順にロードする。
        /// </summary>
        /// <param name="entity"> 対象のブロック。 </param>
        /// <param name="progress"> ブロック全体の進捗の通知先。 </param>
        /// <param name="token"> 処理を中断するトークン。 </param>
        /// <returns> 全シーンをロードできた場合はtrue。 </returns>
        private async Task<bool> ExecuteLoad(
            SuiteLoadEntity entity,
            IProgress<float> progress,
            CancellationToken token)
        {
            int completedSceneCount = 0;
            foreach (IReadOnlyList<string> layer in entity.Layers)
            {
                // 保持と外部保持の記録は、実際のロードを開始する前に確定させる。
                List<Movimento> requests = new(layer.Count);
                foreach (string sceneName in layer)
                {
                    bool isLoadedOutsideBlocks =
                        !_registry.IsHeldByAnyBlock(sceneName) && _loader.IsSceneLoaded(sceneName);
                    if (isLoadedOutsideBlocks) { _registry.MarkExternallyHeld(sceneName); }

                    _registry.AddHolder(sceneName, entity.SuiteName);

                    // 既にロード済みのシーンは、他のブロックや利用側の所有物として再ロードしない。
                    if (!_loader.IsSceneLoaded(sceneName))
                    {
                        requests.Add(new Movimento(sceneName, entity.GetPriority(sceneName)));
                    }
                }

                if (requests.Count > 0)
                {
                    int layerBaseCount = completedSceneCount;
                    IProgress<float> layerProgress = new BlockProgress(
                        value => ReportBlockProgress(
                            entity,
                            progress,
                            layerBaseCount + (value * requests.Count),
                            entity.SceneCount));

                    // 失敗しても既にロードできたシーンは残し、保持の記録もそのままにする。
                    if (!await _loader.LoadScenesAsync(requests, layerProgress, token))
                    {
                        NotifyStateChanged();
                        return false;
                    }
                }

                completedSceneCount += layer.Count;
                ReportBlockProgress(entity, progress, completedSceneCount, entity.SceneCount);
            }

            entity.CompleteLoading();
            progress?.Report(1f);
            NotifyStateChanged();
            return true;
        }

        /// <summary>
        ///     アンロード処理を実行中として登録し、完了後に解除する。
        /// </summary>
        /// <param name="entity"> 対象のブロック。 </param>
        /// <param name="progress"> ブロック全体の進捗の通知先。 </param>
        /// <param name="token"> 処理を中断するトークン。 </param>
        /// <returns> アンロードが必要なシーンをすべて処理できた場合はtrue。 </returns>
        private async Task<bool> RunUnload(
            SuiteLoadEntity entity,
            IProgress<float> progress,
            CancellationToken token)
        {
            Task<bool> executing = ExecuteUnload(entity, progress, token);
            _pendingUnloads[entity.SuiteName] = executing;

            try
            {
                return await executing;
            }
            finally
            {
                if (_pendingUnloads.TryGetValue(entity.SuiteName, out Task<bool> current)
                    && current == executing)
                {
                    _pendingUnloads.Remove(entity.SuiteName);
                }
            }
        }

        /// <summary>
        ///     ブロックの保持を解き、保持が残らないシーンだけをアンロードする。
        /// </summary>
        /// <param name="entity"> 対象のブロック。 </param>
        /// <param name="progress"> ブロック全体の進捗の通知先。 </param>
        /// <param name="token"> 処理を中断するトークン。 </param>
        /// <returns> アンロードが必要なシーンをすべて処理できた場合はtrue。 </returns>
        private async Task<bool> ExecuteUnload(
            SuiteLoadEntity entity,
            IProgress<float> progress,
            CancellationToken token)
        {
            entity.BeginUnloading();
            NotifyStateChanged();

            bool isAllUnloaded = true;
            int processedSceneCount = 0;
            string suiteName = entity.SuiteName;

            // 依存の後ろから解いていき、先行シーンが後に残るようにする。
            for (int layerIndex = entity.Layers.Count - 1; layerIndex >= 0; layerIndex--)
            {
                IReadOnlyList<string> layer = entity.Layers[layerIndex];
                List<string> unloadTargets = new(layer.Count);

                foreach (string sceneName in layer)
                {
                    bool hasNoHolder = _registry.ReleaseHolder(sceneName, suiteName);

                    // 他のブロックの保持、ブロック外のロード、永続指定のどれかがあれば残す。
                    if (!hasNoHolder) { continue; }
                    if (_registry.IsExternallyHeld(sceneName)) { continue; }
                    if (entity.IsPersistent(sceneName)) { continue; }

                    // ロードに失敗して実在しないシーンは、保持だけ解いてアンロードを要求しない。
                    if (!_loader.IsSceneLoaded(sceneName)) { continue; }

                    unloadTargets.Add(sceneName);
                }

                if (unloadTargets.Count > 0)
                {
                    int layerBaseCount = processedSceneCount;
                    IProgress<float> layerProgress = new BlockProgress(
                        value => ReportBlockProgress(
                            entity,
                            progress,
                            layerBaseCount + (value * unloadTargets.Count),
                            entity.SceneCount));

                    try
                    {
                        if (!await _loader.UnloadScenesAsync(unloadTargets, layerProgress, token))
                        {
                            isAllUnloaded = false;
                        }
                    }
                    finally
                    {
                        RestoreHolderForStillLoadedScenes(unloadTargets, suiteName);
                    }
                }

                processedSceneCount += layer.Count;
                ReportBlockProgress(entity, progress, processedSceneCount, entity.SceneCount);
            }

            // 失敗時は実在するシーンと保持を追跡したまま、次の再試行へ引き継ぐ。
            if (isAllUnloaded) { _registry.Remove(suiteName); }

            progress?.Report(1f);
            NotifyStateChanged();
            return isAllUnloaded;
        }

        /// <summary>
        ///     アンロード後もロードされたままのシーンへ、ブロックの保持を戻す。
        /// </summary>
        /// <param name="sceneNames"> アンロードを試みたシーン名。 </param>
        /// <param name="suiteName"> 保持を戻すブロック名。 </param>
        /// <remarks>
        ///     アンロード対象は、他のブロックの保持を判定するために実処理の前に保持を解いている。
        ///     失敗またはキャンセル後もロード中のシーンへ保持を戻し、外部保持との誤認を防ぐ。
        /// </remarks>
        private void RestoreHolderForStillLoadedScenes(
            IReadOnlyList<string> sceneNames,
            string suiteName)
        {
            foreach (string sceneName in sceneNames)
            {
                if (_loader.IsSceneLoaded(sceneName))
                {
                    _registry.AddHolder(sceneName, suiteName);
                }
            }
        }

        /// <summary>
        ///     実行中の処理を、呼び出し側固有のキャンセルを尊重して待機する。
        /// </summary>
        /// <param name="inFlight"> 実行中の処理。 </param>
        /// <param name="token"> この待機だけを中断するトークン。 </param>
        /// <returns> 実行中の処理の結果。 </returns>
        private static async Task<bool> WaitShared(Task<bool> inFlight, CancellationToken token)
        {
            if (!token.CanBeCanceled) { return await inFlight; }

            TaskCompletionSource<bool> cancellationSignal = new();
            using (token.Register(() => cancellationSignal.TrySetCanceled(token)))
            {
                Task completed = await Task.WhenAny(inFlight, cancellationSignal.Task);
                if (completed == cancellationSignal.Task) { await cancellationSignal.Task; }

                return await inFlight;
            }
        }

        /// <summary>
        ///     追跡中のブロックが同じアセット由来か検証する。
        /// </summary>
        /// <param name="entity"> 追跡中のブロック。 </param>
        /// <param name="suiteName"> 要求されたブロック名。 </param>
        /// <param name="assetInstanceId"> 要求されたアセットのインスタンスID。 </param>
        /// <exception cref="InvalidOperationException"> 同名の別アセットの場合。 </exception>
        private static void EnsureSameAsset(
            SuiteLoadEntity entity,
            string suiteName,
            ulong assetInstanceId)
        {
            // 名前が衝突したまま進めると、片方のアセットの保持がもう片方の操作で解かれる。
            if (entity.AssetInstanceId == assetInstanceId) { return; }

            throw new InvalidOperationException(
                $"Suite {suiteName} は別のアセットで既にロードされています。"
                + " ブロック名が重複しないようにしてください。");
        }

        /// <summary>
        ///     ブロック全体の進捗をEntityと呼び出し側へ反映する。
        /// </summary>
        /// <param name="entity"> 対象のブロック。 </param>
        /// <param name="progress"> 呼び出し側の通知先。 </param>
        /// <param name="processedSceneCount"> 処理済みとみなすシーン数。 </param>
        /// <param name="sceneCount"> ブロックのシーン総数。 </param>
        private void ReportBlockProgress(
            SuiteLoadEntity entity,
            IProgress<float> progress,
            float processedSceneCount,
            int sceneCount)
        {
            // シーンを持たないブロックは進捗を割れないため、完了として扱う。
            float value = sceneCount > 0 ? processedSceneCount / sceneCount : 1f;

            if (entity.ReportProgress(value)) { NotifyStateChanged(); }

            progress?.Report(entity.Progress);
        }

        /// <summary>
        ///     追跡状態の変化を購読者へ通知する。
        /// </summary>
        private void NotifyStateChanged() => OnStateChanged?.Invoke();

        /// <summary>
        ///     層の進捗をブロック全体の進捗へ変換して中継する。
        /// </summary>
        private sealed class BlockProgress : IProgress<float>
        {
            #region 外部向けAPI

            /// <summary>
            ///     中継先の処理を指定して生成する。
            /// </summary>
            /// <param name="report"> 層の進捗を受け取る処理。 </param>
            internal BlockProgress(Action<float> report)
            {
                _report = report;
            }

            /// <summary>
            ///     層の進捗を中継する。
            /// </summary>
            /// <param name="value"> 0から1の範囲に正規化された層の進捗。 </param>
            public void Report(float value) => _report?.Invoke(value);

            #endregion

            #region 内部処理

            private readonly Action<float> _report;

            #endregion
        }

        #endregion
    }
}
