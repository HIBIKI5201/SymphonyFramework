using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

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
        /// <exception cref="ArgumentNullException"> いずれかの引数がnullの場合。 </exception>
        internal CrossLoadService(
            LoadRegistry registry,
            LoadService loadService,
            ILoader loader)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _loadService = loadService ?? throw new ArgumentNullException(nameof(loadService));
            _loader = loader ?? throw new ArgumentNullException(nameof(loader));
        }

        /// <summary> 切り替えが進行中かどうか。 </summary>
        internal bool IsRunning => _current.HasValue;

        /// <summary>
        ///     進行中の切り替えの対象か判定する。
        /// </summary>
        /// <param name="sceneName"> 判定するシーン名。 </param>
        /// <returns> 前後どちらかのシーンの場合はtrue。 </returns>
        internal bool IsTarget(string sceneName) =>
            _current.HasValue
            && (string.Equals(_current.Value.FromMovimento.SceneName, sceneName, StringComparison.Ordinal)
                || string.Equals(_current.Value.ToMovimento.SceneName, sceneName, StringComparison.Ordinal));

        /// <summary>
        ///     Strettoの順序でシーンを切り替える。
        /// </summary>
        /// <param name="stretto"> 前後のシーンと順序。 </param>
        /// <param name="progress"> 次のシーンのロード進捗の通知先。 </param>
        /// <param name="token"> 切り替えを取りやめるトークン。 </param>
        /// <returns> 次のシーンへ替わり、前のシーンをアンロードできた場合はtrue。 </returns>
        /// <exception cref="InvalidOperationException"> 別の切り替えが進行中、または対象が処理中の場合。 </exception>
        /// <exception cref="InitializationException"> 次のシーンの初期化に失敗した場合。 </exception>
        internal async Task<bool> CrossLoad(
            Stretto stretto,
            IProgress<float> progress,
            CancellationToken token)
        {
            // 状態を変える前に、同時に進められない要求とキャンセル済みの要求を退ける。
            if (IsRunning)
            {
                throw new InvalidOperationException(
                    "別のシーンの切り替えが進行中です。完了後に呼び出してください。");
            }

            EnsureNotInTransition(stretto.FromMovimento.SceneName);
            EnsureNotInTransition(stretto.ToMovimento.SceneName);
            token.ThrowIfCancellationRequested();

            _current = stretto;
            try
            {
                return stretto.Order switch
                {
                    CrossLoadOrderEnum.LoadFirst => await RunLoadFirst(stretto, progress, token),
                    CrossLoadOrderEnum.UnloadFirst => await RunUnloadFirst(stretto, progress),
                    CrossLoadOrderEnum.Parallel => await RunParallel(stretto, progress),
                    CrossLoadOrderEnum.Overlap => await RunOverlap(stretto, progress, token),
                    _ => throw new ArgumentOutOfRangeException(nameof(stretto)),
                };
            }
            finally
            {
                _current = null;
            }
        }

        #endregion

        #region 内部処理

        private readonly LoadRegistry _registry;
        private readonly LoadService _loadService;
        private readonly ILoader _loader;

        private Stretto? _current;

        /// <summary>
        ///     次のシーンを眠らせてロードし、入れ替えてから前のシーンをアンロードする。
        /// </summary>
        /// <param name="stretto"> 前後のシーンと順序。 </param>
        /// <param name="progress"> ロード進捗の通知先。 </param>
        /// <param name="token"> 入れ替える前までに切り替えを取りやめるトークン。 </param>
        /// <returns> 切り替えに成功した場合はtrue。 </returns>
        private async Task<bool> RunLoadFirst(
            Stretto stretto,
            IProgress<float> progress,
            CancellationToken token)
        {
            string from = stretto.FromMovimento.SceneName;
            string to = stretto.ToMovimento.SceneName;
            string previousActive = _registry.ActiveSceneName;

            bool isAlreadyLoaded = IsLoaded(to);
            if (!await LoadIfNeeded(stretto, isAlreadyLoaded, true, progress)) { return false; }

            await ThrowIfCanceled(to, isAlreadyLoaded, token);

            // 前のシーンのOnDisableで登録を外してから起こし、同じ型のサービスを入れ替えられるようにする。
            _loader.SleepScene(from);
            try
            {
                SelectActiveScene(stretto, previousActive);
                await FinishIfNeeded(stretto, isAlreadyLoaded);
            }
            catch
            {
                // 前のシーンを起こす前に次のシーンを眠らせ、登録を空けてから元の状態へ戻す。
                if (!isAlreadyLoaded) { _loader.SleepScene(to); }

                _loader.WakeScene(from);
                RestoreActiveScene(previousActive);
                await DiscardNext(to, isAlreadyLoaded);
                throw;
            }

            return await UnloadPrevious(from);
        }

        /// <summary>
        ///     前後のシーンを両方動かしてから、前のシーンをアンロードする。
        /// </summary>
        /// <param name="stretto"> 前後のシーンと順序。 </param>
        /// <param name="progress"> ロード進捗の通知先。 </param>
        /// <param name="token"> 前のシーンを消す前までに切り替えを取りやめるトークン。 </param>
        /// <returns> 切り替えに成功した場合はtrue。 </returns>
        private async Task<bool> RunOverlap(
            Stretto stretto,
            IProgress<float> progress,
            CancellationToken token)
        {
            string to = stretto.ToMovimento.SceneName;
            string previousActive = _registry.ActiveSceneName;

            bool isAlreadyLoaded = IsLoaded(to);
            if (!await LoadIfNeeded(stretto, isAlreadyLoaded, false, progress)) { return false; }

            try
            {
                await FinishIfNeeded(stretto, isAlreadyLoaded);
            }
            catch
            {
                await DiscardNext(to, isAlreadyLoaded);
                throw;
            }

            await ThrowIfCanceled(to, isAlreadyLoaded, token);

            SelectActiveScene(stretto, previousActive);
            return await UnloadPrevious(stretto.FromMovimento.SceneName);
        }

        /// <summary>
        ///     前のシーンをアンロードしてから、次のシーンをロードする。
        /// </summary>
        /// <param name="stretto"> 前後のシーンと順序。 </param>
        /// <param name="progress"> ロード進捗の通知先。 </param>
        /// <returns> 切り替えに成功した場合はtrue。 </returns>
        private async Task<bool> RunUnloadFirst(Stretto stretto, IProgress<float> progress)
        {
            string from = stretto.FromMovimento.SceneName;
            string previousActive = _registry.ActiveSceneName;
            bool isAlreadyLoaded = IsLoaded(stretto.ToMovimento.SceneName);

            BridgeIfOnlyLoaded(from);
            if (!await _loadService.UnloadScene(from))
            {
                // 前のシーンが残っているため、次のシーンへは進まずそのまま続ける。
                await _loader.RemoveBridgeSceneAsync();
                return false;
            }

            if (!await LoadIfNeeded(stretto, isAlreadyLoaded, false, progress)) { return false; }

            await EnterWithoutPrevious(stretto, isAlreadyLoaded, previousActive);
            return true;
        }

        /// <summary>
        ///     前のシーンのアンロードと次のシーンのロードを同時に始める。
        /// </summary>
        /// <param name="stretto"> 前後のシーンと順序。 </param>
        /// <param name="progress"> ロード進捗の通知先。 </param>
        /// <returns> 切り替えに成功した場合はtrue。 </returns>
        private async Task<bool> RunParallel(Stretto stretto, IProgress<float> progress)
        {
            string from = stretto.FromMovimento.SceneName;
            string previousActive = _registry.ActiveSceneName;
            bool isAlreadyLoaded = IsLoaded(stretto.ToMovimento.SceneName);

            // 完了の順が決まらないため、先に眠らせて登録を外し、次のシーンの登録を必ず通す。
            BridgeIfOnlyLoaded(from);
            _loader.SleepScene(from);

            Task<bool> unloading = _loadService.UnloadScene(from);
            Task<bool> loading = LoadIfNeeded(stretto, isAlreadyLoaded, false, progress);
            await Task.WhenAll(unloading, loading);
            bool isUnloaded = await unloading;

            if (!await loading)
            {
                // 両方に失敗した場合だけは前のシーンが残っているため、起こして続ける。
                if (!isUnloaded)
                {
                    _loader.WakeScene(from);
                    RestoreActiveScene(previousActive);
                    await _loader.RemoveBridgeSceneAsync();
                }

                return false;
            }

            await EnterWithoutPrevious(stretto, isAlreadyLoaded, previousActive);
            return isUnloaded;
        }

        /// <summary>
        ///     戻る先が無い順序で、次のシーンを完了させてつなぎのシーンを片付ける。
        /// </summary>
        /// <param name="stretto"> 前後のシーンと順序。 </param>
        /// <param name="isAlreadyLoaded"> 次のシーンが切り替え前からロード済みだった場合はtrue。 </param>
        /// <param name="previousActive"> 切り替え前のActive Scene名。 </param>
        /// <returns> 完了処理を表すTask。 </returns>
        private async Task EnterWithoutPrevious(
            Stretto stretto,
            bool isAlreadyLoaded,
            string previousActive)
        {
            string to = stretto.ToMovimento.SceneName;
            try
            {
                SelectActiveScene(stretto, previousActive);
                await FinishIfNeeded(stretto, isAlreadyLoaded);
            }
            catch
            {
                // 片付けると1つも残らない場合に備え、つなぎのシーンを用意してから消す。
                if (!isAlreadyLoaded) { BridgeIfOnlyLoaded(to); }

                await DiscardNext(to, isAlreadyLoaded);
                throw;
            }

            await _loader.RemoveBridgeSceneAsync();
        }

        /// <summary>
        ///     入れ替えを終えた後に、前のシーンをアンロードする。
        /// </summary>
        /// <param name="from"> アンロードするシーン名。 </param>
        /// <returns> アンロードに成功した場合はtrue。 </returns>
        private async Task<bool> UnloadPrevious(string from)
        {
            bool isUnloaded = await _loadService.UnloadScene(from);

            // 以前の失敗で残ったつなぎのシーンは、次のシーンが動き始めたここで不要になる。
            await _loader.RemoveBridgeSceneAsync();
            return isUnloaded;
        }

        /// <summary>
        ///     次のシーンが未ロードの場合だけ、完了状態へ進めずにロードする。
        /// </summary>
        /// <param name="stretto"> 前後のシーンと順序。 </param>
        /// <param name="isAlreadyLoaded"> 切り替え前からロード済みだった場合はtrue。 </param>
        /// <param name="isDormant"> 眠らせておく場合はtrue。 </param>
        /// <param name="progress"> ロード進捗の通知先。 </param>
        /// <returns> 次のシーンを使える場合はtrue。 </returns>
        private async Task<bool> LoadIfNeeded(
            Stretto stretto,
            bool isAlreadyLoaded,
            bool isDormant,
            IProgress<float> progress)
        {
            if (isAlreadyLoaded)
            {
                progress?.Report(1f);
                return true;
            }

            return await _loadService.LoadHeldScene(stretto.ToMovimento, isDormant, progress);
        }

        /// <summary>
        ///     次のシーンを起こし、この切り替えでロードした場合だけ初期化まで進める。
        /// </summary>
        /// <param name="stretto"> 前後のシーンと順序。 </param>
        /// <param name="isAlreadyLoaded"> 切り替え前からロード済みだった場合はtrue。 </param>
        /// <returns> 初期化の完了までを表すTask。 </returns>
        private async Task FinishIfNeeded(Stretto stretto, bool isAlreadyLoaded)
        {
            if (isAlreadyLoaded)
            {
                // 以前の切り替えでアンロードに失敗し、眠ったまま残っている場合がある。
                _loader.WakeScene(stretto.ToMovimento.SceneName);
                return;
            }

            await _loadService.FinishHeldScene(stretto.ToMovimento);
        }

        /// <summary>
        ///     この切り替えでロードした次のシーンを片付ける。
        /// </summary>
        /// <param name="to"> 片付けるシーン名。 </param>
        /// <param name="isAlreadyLoaded"> 切り替え前からロード済みだった場合はtrue。 </param>
        /// <returns> 片付けを表すTask。 </returns>
        private async Task DiscardNext(string to, bool isAlreadyLoaded)
        {
            // 切り替え前からあったシーンは、利用側の所有物として残す。
            if (isAlreadyLoaded) { return; }

            await _loadService.UnloadScene(to);
        }

        /// <summary>
        ///     キャンセルされていれば、次のシーンを片付けてから通知する。
        /// </summary>
        /// <param name="to"> 片付けるシーン名。 </param>
        /// <param name="isAlreadyLoaded"> 切り替え前からロード済みだった場合はtrue。 </param>
        /// <param name="token"> 確認するトークン。 </param>
        /// <returns> 片付けを表すTask。 </returns>
        /// <remarks> Unityのロードは中断できないため、完了を待った後のここで確認する。 </remarks>
        private async Task ThrowIfCanceled(
            string to,
            bool isAlreadyLoaded,
            CancellationToken token)
        {
            if (!token.IsCancellationRequested) { return; }

            await DiscardNext(to, isAlreadyLoaded);
            token.ThrowIfCancellationRequested();
        }

        /// <summary>
        ///     前のシーンがActiveだった場合は必ず、それ以外は優先度に従って次のシーンをActiveにする。
        /// </summary>
        /// <param name="stretto"> 前後のシーンと順序。 </param>
        /// <param name="previousActive"> 切り替え前のActive Scene名。 </param>
        private void SelectActiveScene(Stretto stretto, string previousActive)
        {
            Movimento next = stretto.ToMovimento;
            int priority = _registry.TryGet(next.SceneName, out LoadEntity entity)
                ? entity.Priority
                : next.Priority;

            bool wasPreviousActive = string.Equals(
                previousActive,
                stretto.FromMovimento.SceneName,
                StringComparison.Ordinal);
            if (wasPreviousActive || _registry.ActiveScenePriority <= priority)
            {
                _loadService.TrySetActiveScene(next.SceneName);
            }
        }

        /// <summary>
        ///     切り替え前のActive Sceneへ戻す。
        /// </summary>
        /// <param name="previousActive"> 切り替え前のActive Scene名。無かった場合はnull。 </param>
        private void RestoreActiveScene(string previousActive)
        {
            if (!string.IsNullOrEmpty(previousActive)) { _loadService.TrySetActiveScene(previousActive); }
        }

        /// <summary>
        ///     指定したシーンしか残っていない場合に、つなぎのシーンを用意する。
        /// </summary>
        /// <param name="sceneName"> これから消すシーン名。 </param>
        private void BridgeIfOnlyLoaded(string sceneName)
        {
            IReadOnlyList<string> loadedSceneNames = _loader.GetLoadedSceneNames();
            for (int i = 0; i < loadedSceneNames.Count; i++)
            {
                if (!string.Equals(loadedSceneNames[i], sceneName, StringComparison.Ordinal)) { return; }
            }

            // Unityは最後の1シーンをアンロードできない。
            if (0 < loadedSceneNames.Count) { _loader.CreateBridgeScene(); }
        }

        /// <summary>
        ///     Unityでロード済みか判定する。
        /// </summary>
        /// <param name="sceneName"> 判定するシーン名。 </param>
        /// <returns> ロード済みの場合はtrue。 </returns>
        private bool IsLoaded(string sceneName) => _loadService.TryGetLoadedScene(sceneName, out _);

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

        #endregion
    }
}
