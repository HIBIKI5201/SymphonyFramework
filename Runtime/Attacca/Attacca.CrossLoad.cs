using System;
using System.Collections.Generic;
using System.Threading;

using SymphonyFramework.Debugger;
using SymphonyFramework.Exceptions;
using SymphonyFramework.SuiteModule;

using UnityEngine;
using UnityEngine.SceneManagement;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.AttaccaModule
{
    /// <remarks>
    ///     シーンAからBへの切り替えを、1つの操作として行うメソッドをまとめる。
    ///     進行中の切り替えは1つだけで、対象のシーンへの他の操作はその間断る。
    /// </remarks>
    public static partial class Attacca
    {
        #region 外部向けAPI

        /// <summary>
        ///     Strettoに従ってシーンを切り替える。
        /// </summary>
        /// <param name="stretto"> 前後のシーンと順序。 </param>
        /// <param name="progress"> 次のシーンのロード進捗の通知先。 </param>
        /// <param name="token"> 切り替えを取りやめるためのトークン。 </param>
        /// <returns> 次のシーンへ替わり、前のシーンをアンロードできた場合はtrue。 </returns>
        /// <exception cref="ArgumentException"> strettoが未初期化の既定値の場合。 </exception>
        /// <exception cref="ArgumentNullException"> Suiteのアセットが破棄されている場合。 </exception>
        /// <exception cref="InvalidOperationException"> 別の切り替えが進行中、または対象がロード中かアンロード中の場合。 </exception>
        /// <exception cref="SuitePlanException"> 次のSuiteの依存グラフを解決できない場合。 </exception>
        /// <exception cref="InitializationException"> 次のシーンの依存注入または非同期初期化に失敗した場合。 </exception>
        /// <exception cref="OperationCanceledException"> 引き返せるうちにキャンセルされた場合。 </exception>
        /// <exception cref="NotInitializedException"> Attaccaが未初期化の場合。 </exception>
        /// <remarks>
        ///     LoadFirstとOverlapは、失敗とキャンセルのどちらでも前のシーンをそのまま続ける。
        ///     UnloadFirstとParallelは始めると引き返せないため、トークンは開始前だけ確認する。
        /// </remarks>
        public static Awaitable<bool> CrossLoadAsync(
            Stretto stretto,
            IProgress<float> progress = null,
            CancellationToken token = default)
        {
            EnsureInitialized();
            ValidateStretto(stretto);
            if (IsPreviousHeldBySuite(stretto)) { return SymphonyFramework.Utility.Awaitable.FromResult(false); }

            return SymphonyFramework.Utility.Awaitable.FromTask(
                _crossLoadService.CrossLoad(
                    CreateFromTarget(stretto),
                    CreateToTarget(stretto),
                    stretto.Order,
                    progress,
                    token));
        }

        /// <summary>
        ///     指定した2つのシーンを切り替える。
        /// </summary>
        /// <param name="from"> アンロードするシーン。優先度は使わない。 </param>
        /// <param name="to"> ロードするシーンと優先度。 </param>
        /// <param name="order"> アンロードとロードの順序。 </param>
        /// <param name="progress"> 次のシーンのロード進捗の通知先。 </param>
        /// <param name="token"> 切り替えを取りやめるためのトークン。 </param>
        /// <returns> 次のシーンへ替わり、前のシーンをアンロードできた場合はtrue。 </returns>
        /// <exception cref="ArgumentException"> 未初期化のMovimentoを渡した場合、または前後が同じシーンの場合。 </exception>
        /// <remarks> 例外と失敗時の動きは <see cref="CrossLoadAsync(Stretto, IProgress{float}, CancellationToken)" /> と同じ。 </remarks>
        public static Awaitable<bool> CrossLoadAsync(
            Movimento from,
            Movimento to,
            CrossLoadOrderEnum order = CrossLoadOrderEnum.LoadFirst,
            IProgress<float> progress = null,
            CancellationToken token = default) =>
            CrossLoadAsync(new Stretto(from, to, order), progress, token);

        /// <summary>
        ///     2つのSuiteを切り替える。両方にあるシーンは落とさない。
        /// </summary>
        /// <param name="from"> アンロードするSuite。 </param>
        /// <param name="to"> ロードするSuite。 </param>
        /// <param name="order"> アンロードとロードの順序。 </param>
        /// <param name="progress"> 次のシーンのロード進捗の通知先。 </param>
        /// <param name="token"> 切り替えを取りやめるためのトークン。 </param>
        /// <returns> 次のシーンへ替わり、前のシーンをアンロードできた場合はtrue。 </returns>
        /// <exception cref="ArgumentNullException"> Suiteがnullの場合。 </exception>
        /// <remarks> 例外と失敗時の動きは <see cref="CrossLoadAsync(Stretto, IProgress{float}, CancellationToken)" /> と同じ。 </remarks>
        public static Awaitable<bool> CrossLoadAsync(
            SuiteAsset from,
            SuiteAsset to,
            CrossLoadOrderEnum order = CrossLoadOrderEnum.LoadFirst,
            IProgress<float> progress = null,
            CancellationToken token = default) =>
            CrossLoadAsync(new Stretto(from, to, order), progress, token);

        /// <summary>
        ///     シーンからSuiteへ切り替える。
        /// </summary>
        /// <param name="from"> アンロードするシーン。優先度は使わない。 </param>
        /// <param name="to"> ロードするSuite。 </param>
        /// <param name="order"> アンロードとロードの順序。 </param>
        /// <param name="progress"> 次のシーンのロード進捗の通知先。 </param>
        /// <param name="token"> 切り替えを取りやめるためのトークン。 </param>
        /// <returns> 次のシーンへ替わり、前のシーンをアンロードできた場合はtrue。 </returns>
        /// <exception cref="ArgumentNullException"> Suiteがnullの場合。 </exception>
        /// <remarks> 例外と失敗時の動きは <see cref="CrossLoadAsync(Stretto, IProgress{float}, CancellationToken)" /> と同じ。 </remarks>
        public static Awaitable<bool> CrossLoadAsync(
            Movimento from,
            SuiteAsset to,
            CrossLoadOrderEnum order = CrossLoadOrderEnum.LoadFirst,
            IProgress<float> progress = null,
            CancellationToken token = default) =>
            CrossLoadAsync(new Stretto(from, to, order), progress, token);

        /// <summary>
        ///     Suiteからシーンへ切り替える。
        /// </summary>
        /// <param name="from"> アンロードするSuite。 </param>
        /// <param name="to"> ロードするシーンと優先度。 </param>
        /// <param name="order"> アンロードとロードの順序。 </param>
        /// <param name="progress"> 次のシーンのロード進捗の通知先。 </param>
        /// <param name="token"> 切り替えを取りやめるためのトークン。 </param>
        /// <returns> 次のシーンへ替わり、前のシーンをアンロードできた場合はtrue。 </returns>
        /// <exception cref="ArgumentNullException"> Suiteがnullの場合。 </exception>
        /// <remarks> 例外と失敗時の動きは <see cref="CrossLoadAsync(Stretto, IProgress{float}, CancellationToken)" /> と同じ。 </remarks>
        public static Awaitable<bool> CrossLoadAsync(
            SuiteAsset from,
            Movimento to,
            CrossLoadOrderEnum order = CrossLoadOrderEnum.LoadFirst,
            IProgress<float> progress = null,
            CancellationToken token = default) =>
            CrossLoadAsync(new Stretto(from, to, order), progress, token);

        /// <summary>
        ///     シーン名を指定して2つのシーンを切り替える。
        /// </summary>
        /// <param name="fromSceneName"> アンロードするシーン名。 </param>
        /// <param name="toSceneName"> ロードするシーン名。優先度は0になる。 </param>
        /// <param name="order"> アンロードとロードの順序。 </param>
        /// <param name="progress"> 次のシーンのロード進捗の通知先。 </param>
        /// <param name="token"> 切り替えを取りやめるためのトークン。 </param>
        /// <returns> 次のシーンへ替わり、前のシーンをアンロードできた場合はtrue。 </returns>
        /// <exception cref="ArgumentException"> シーン名がnull、空、空白の場合、または前後が同じシーンの場合。 </exception>
        /// <remarks> 例外と失敗時の動きは <see cref="CrossLoadAsync(Stretto, IProgress{float}, CancellationToken)" /> と同じ。 </remarks>
        public static Awaitable<bool> CrossLoadAsync(
            string fromSceneName,
            string toSceneName,
            CrossLoadOrderEnum order = CrossLoadOrderEnum.LoadFirst,
            IProgress<float> progress = null,
            CancellationToken token = default) =>
            CrossLoadAsync(new Movimento(fromSceneName), new Movimento(toSceneName), order, progress, token);

        /// <summary>
        ///     次のシーンを用意し、入れ替えの合図を待つ状態で止める。
        /// </summary>
        /// <param name="stretto"> 前後の対象と順序。順序はLoadFirstかOverlap。 </param>
        /// <param name="progress"> 次のシーンのロード進捗の通知先。 </param>
        /// <param name="token"> 用意を取りやめるためのトークン。 </param>
        /// <returns> 用意できた場合はtrue。ロードの失敗と、CancelCrossLoadAsyncによる取り消しではfalse。 </returns>
        /// <exception cref="ArgumentException"> strettoが未初期化の既定値の場合、または順序がUnloadFirstかParallelの場合。 </exception>
        /// <exception cref="ArgumentNullException"> Suiteのアセットが破棄されている場合。 </exception>
        /// <exception cref="InvalidOperationException"> 別の切り替えが進行中、または対象がロード中かアンロード中の場合。 </exception>
        /// <exception cref="SuitePlanException"> 次のSuiteの依存グラフを解決できない場合。 </exception>
        /// <exception cref="InitializationException"> Overlapで、次のシーンの初期化に失敗した場合。 </exception>
        /// <exception cref="OperationCanceledException"> トークンがキャンセルされた場合。 </exception>
        /// <exception cref="NotInitializedException"> Attaccaが未初期化の場合。 </exception>
        /// <remarks>
        ///     LoadFirstでは次のシーンを眠らせておく。Overlapでは次のシーンも動き始める。
        ///     trueが返ったら、CompleteCrossLoadAsyncかCancelCrossLoadAsyncで必ず終える。
        /// </remarks>
        public static Awaitable<bool> PrepareCrossLoadAsync(
            Stretto stretto,
            IProgress<float> progress = null,
            CancellationToken token = default)
        {
            EnsureInitialized();
            ValidateStretto(stretto);
            if (stretto.Order != CrossLoadOrderEnum.LoadFirst && stretto.Order != CrossLoadOrderEnum.Overlap)
            {
                throw new ArgumentException(
                    $"{stretto.Order} は用意の時点で前のシーンが無くなるため、段階を分けられません。CrossLoadAsyncを使ってください。",
                    nameof(stretto));
            }

            if (IsPreviousHeldBySuite(stretto)) { return SymphonyFramework.Utility.Awaitable.FromResult(false); }

            return SymphonyFramework.Utility.Awaitable.FromTask(
                _crossLoadService.Prepare(
                    CreateFromTarget(stretto),
                    CreateToTarget(stretto),
                    stretto.Order,
                    progress,
                    token));
        }

        /// <summary>
        ///     用意した次のシーンへ入れ替える。前のシーンは、まだアンロードしない。
        /// </summary>
        /// <returns> 次のシーンへ替わった場合はtrue。既に入れ替え済みの場合もtrue。 </returns>
        /// <exception cref="InvalidOperationException"> 用意が済んだ切り替えが無い場合。 </exception>
        /// <exception cref="InitializationException"> 次のシーンの初期化に失敗した場合。前のシーンへ戻して切り替えを終える。 </exception>
        /// <exception cref="NotInitializedException"> Attaccaが未初期化の場合。 </exception>
        /// <remarks> LoadFirstでは前のシーンを眠らせて次のシーンを起こす。OverlapではActive Sceneだけを替える。 </remarks>
        public static Awaitable<bool> EnterCrossLoadAsync()
        {
            EnsureInitialized();
            return SymphonyFramework.Utility.Awaitable.FromTask(_crossLoadService.Enter());
        }

        /// <summary>
        ///     前のシーンをアンロードし、切り替えを終える。まだ入れ替えていない場合は、入れ替えから行う。
        /// </summary>
        /// <returns> 前のシーンをアンロードできた場合はtrue。 </returns>
        /// <exception cref="InvalidOperationException"> 用意が済んだ切り替えが無い場合。 </exception>
        /// <exception cref="InitializationException"> 次のシーンの初期化に失敗した場合。前のシーンへ戻して切り替えを終える。 </exception>
        /// <exception cref="NotInitializedException"> Attaccaが未初期化の場合。 </exception>
        public static Awaitable<bool> CompleteCrossLoadAsync()
        {
            EnsureInitialized();
            return SymphonyFramework.Utility.Awaitable.FromTask(_crossLoadService.Complete());
        }

        /// <summary>
        ///     切り替えを取り消す。次のシーンを片付け、前のシーンを続ける。
        /// </summary>
        /// <returns> 次のシーンを残さず片付けた場合はtrue。 </returns>
        /// <exception cref="InvalidOperationException"> 取り消せる切り替えが無い場合。入れ替えとアンロードの途中も含む。 </exception>
        /// <exception cref="NotInitializedException"> Attaccaが未初期化の場合。 </exception>
        /// <remarks>
        ///     用意の途中なら、ロードの終了を待ってから片付ける。
        ///     入れ替えた後に取り消すと、前のシーンのOnEnableがもう一度走る。
        /// </remarks>
        public static Awaitable<bool> CancelCrossLoadAsync()
        {
            EnsureInitialized();
            return SymphonyFramework.Utility.Awaitable.FromTask(_crossLoadService.Cancel());
        }

        /// <summary>
        ///     進行中の切り替えの状態を取得する。
        /// </summary>
        /// <param name="info"> 取得できたスナップショット。 </param>
        /// <returns> 切り替えが進行中の場合はtrue。 </returns>
        /// <exception cref="NotInitializedException"> Attaccaが未初期化の場合。 </exception>
        public static bool TryGetStrettoInfo(out StrettoInfo info)
        {
            EnsureInitialized();
            if (!_crossLoadService.IsRunning)
            {
                info = default;
                return false;
            }

            info = LoadQuery.CreateInfo(_crossLoadService.Current);
            return true;
        }

        #endregion

        #region 内部処理

        private static CrossLoadService _crossLoadService;
        private static StrettoViewModel _strettoViewModel;

        /// <summary> Compositionが所有する現在のStretto ViewModel。 </summary>
        internal static StrettoViewModel CurrentStrettoViewModel => _strettoViewModel;

        /// <summary> 切り替えを扱う内部状態がそろっているか。 </summary>
        private static bool IsCrossLoadInitialized =>
            _crossLoadService != null
            && _strettoViewModel != null;

        /// <summary>
        ///     シーンとSuiteの内部状態を土台に、切り替えを扱う内部状態を組み立てる。
        /// </summary>
        private static void InitializeCrossLoad()
        {
            _crossLoadService = new CrossLoadService(_registry, _service, _loader, _suiteRegistry, _suiteService);
            _strettoViewModel = new StrettoViewModel(_crossLoadService);
        }

        /// <summary>
        ///     切り替えを扱う内部状態を破棄する。
        /// </summary>
        private static void ResetCrossLoadState()
        {
            _strettoViewModel?.Dispose();
            _strettoViewModel = null;
            _crossLoadService = null;
        }

        /// <summary>
        ///     切り替えを始められるStrettoか検証する。
        /// </summary>
        /// <param name="stretto"> 検証するStretto。 </param>
        private static void ValidateStretto(Stretto stretto)
        {
            // コンストラクタの検証を通らないStrettoの既定値を、非同期処理の開始前に拒否する。
            if (stretto == default)
            {
                throw new ArgumentException("切り替えるシーンを指定してください。", nameof(stretto));
            }

            // Strettoを作った後に、アセットが破棄されている場合がある。
            if (stretto.HasFromSuite && stretto.FromSuite == null) { throw new ArgumentNullException(nameof(stretto)); }

            if (stretto.HasToSuite) { ValidateSuite(stretto.ToSuite); }
        }

        /// <summary>
        ///     Suiteが保持中のシーンを、シーン名で消そうとしているか判定し、該当すれば警告を出す。
        /// </summary>
        /// <param name="stretto"> 判定するStretto。 </param>
        /// <returns> 該当する場合はtrue。 </returns>
        /// <remarks> Suite側の状態が壊れるため、該当する切り替えは始めない。 </remarks>
        private static bool IsPreviousHeldBySuite(Stretto stretto) =>
            !stretto.HasFromSuite && IsHeldBySuite(stretto.FromMovimento.SceneName);

        /// <summary>
        ///     前の対象を、Unityオブジェクトへの参照を持たない形へ変換する。
        /// </summary>
        /// <param name="stretto"> 変換元のStretto。 </param>
        /// <returns> 前の対象。 </returns>
        private static CrossLoadTarget CreateFromTarget(Stretto stretto) =>
            stretto.HasFromSuite ? CreateTarget(stretto.FromSuite) : new CrossLoadTarget(stretto.FromMovimento);

        /// <summary>
        ///     次の対象を、Unityオブジェクトへの参照を持たない形へ変換する。
        /// </summary>
        /// <param name="stretto"> 変換元のStretto。 </param>
        /// <returns> 次の対象。 </returns>
        private static CrossLoadTarget CreateToTarget(Stretto stretto) =>
            stretto.HasToSuite ? CreateTarget(stretto.ToSuite) : new CrossLoadTarget(stretto.ToMovimento);

        /// <summary>
        ///     Suiteを切り替えの対象へ変換する。
        /// </summary>
        /// <param name="suite"> 変換するSuite。 </param>
        /// <returns> 切り替えの対象。 </returns>
        private static CrossLoadTarget CreateTarget(SuiteAsset suite) =>
            new(suite.SuiteName, SymphonyFramework.Utility.ObjectIdUtil.GetObjectId(suite), suite.Entries);

        /// <summary>
        ///     単体のロードを、進行中の切り替えのために断るか判定する。
        /// </summary>
        /// <param name="sceneName"> ロードするシーン名。 </param>
        /// <param name="mode"> ロード方式。 </param>
        /// <returns> 断る場合はtrue。 </returns>
        private static bool IsBlockedByCrossLoad(string sceneName, LoadSceneMode mode)
        {
            // Single相当は対象以外の全シーンを消すため、名前に関わらず切り替えとぶつかる。
            if (mode == LoadSceneMode.Single && _crossLoadService.IsRunning)
            {
                LogCrossLoadConflict(sceneName);
                return true;
            }

            return IsInCrossLoad(sceneName);
        }

        /// <summary>
        ///     進行中の切り替えの対象を1つでも含むか判定し、含むなら警告を出す。
        /// </summary>
        /// <param name="sceneNames"> 判定するシーン名の一覧。 </param>
        /// <returns> 含む場合はtrue。 </returns>
        private static bool IsAnyInCrossLoad(IEnumerable<string> sceneNames)
        {
            foreach (string sceneName in sceneNames)
            {
                if (IsInCrossLoad(sceneName)) { return true; }
            }

            return false;
        }

        /// <summary>
        ///     進行中の切り替えの対象か判定し、対象なら警告を出す。
        /// </summary>
        /// <param name="sceneName"> 判定するシーン名。 </param>
        /// <returns> 対象の場合はtrue。 </returns>
        private static bool IsInCrossLoad(string sceneName)
        {
            if (!_crossLoadService.IsTarget(sceneName)) { return false; }

            LogCrossLoadConflict(sceneName);
            return true;
        }

        /// <summary>
        ///     切り替えとぶつかる操作を断ったことを知らせる。
        /// </summary>
        /// <param name="sceneName"> 操作の対象だったシーン名。 </param>
        private static void LogCrossLoadConflict(string sceneName) =>
            Logger.LogDirectForDebug(
                $"[{nameof(Attacca)}] シーンの切り替え中のため、{sceneName} への操作を行いません。CrossLoadAsyncの完了後に呼び出してください。",
                LogKindEnum.Warning);

        #endregion
    }
}
