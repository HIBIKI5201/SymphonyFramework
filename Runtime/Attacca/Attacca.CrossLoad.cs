using System;
using System.Collections.Generic;
using System.Threading;

using SymphonyFramework.Debugger;
using SymphonyFramework.Exceptions;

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
        /// <exception cref="InvalidOperationException"> 別の切り替えが進行中、または対象のシーンがロード中かアンロード中の場合。 </exception>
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

            // コンストラクタの検証を通らないStrettoの既定値を、非同期処理の開始前に拒否する。
            if (stretto == default)
            {
                throw new ArgumentException("切り替えるシーンを指定してください。", nameof(stretto));
            }

            // Suiteが保持中のシーンを消すとSuite側の状態が壊れるため、何も始めない。
            if (IsHeldBySuite(stretto.FromMovimento.SceneName))
            {
                return SymphonyFramework.Utility.Awaitable.FromResult(false);
            }

            return SymphonyFramework.Utility.Awaitable.FromTask(
                _crossLoadService.CrossLoad(stretto, progress, token));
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

        #endregion

        #region 内部処理

        private static CrossLoadService _crossLoadService;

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
