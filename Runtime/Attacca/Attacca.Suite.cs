using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using SymphonyFramework.Exceptions;
using SymphonyFramework.SuiteModule;

using UnityEngine;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.AttaccaModule
{
    /// <remarks>
    ///     Suite（依存関係を持つシーンの組）を受け取る操作をまとめる。
    ///     **Suite単位のロードと、シーン名やMovimentoによる単体ロードは併用できる。**
    ///     Suiteは自分が保持しているシーンだけをアンロードし、外でロードされたシーンには手を触れない。
    /// </remarks>
    public static partial class Attacca
    {
        #region 外部向けAPI

        /// <summary>
        ///     Suiteの全シーンを依存順にロードする。
        /// </summary>
        /// <param name="suite"> ロードするSuiteアセット。 </param>
        /// <param name="progress"> Suite全体の進捗の通知先。 </param>
        /// <param name="token"> ロード処理を中断するためのトークン。 </param>
        /// <returns> 全シーンをロードできた場合はtrue。 </returns>
        /// <exception cref="ArgumentNullException"> suiteがnullの場合。 </exception>
        /// <exception cref="ArgumentException"> suiteにエントリが1件も無い場合。 </exception>
        /// <exception cref="SuitePlanException"> 依存グラフを解決できない場合。 </exception>
        /// <exception cref="InvalidOperationException"> 同名の別アセットが追跡中、または同じSuiteがアンロード中の場合。 </exception>
        /// <exception cref="NotInitializedException"> Attaccaが未初期化の場合。 </exception>
        public static Awaitable<bool> LoadAsync(
            SuiteAsset suite,
            IProgress<float> progress = null,
            CancellationToken token = default)
        {
            // 非同期処理を開始する前に、同期的に引数と初期化状態を検証する。
            EnsureInitialized();
            ValidateSuite(suite);
            if (IsAnyInCrossLoad(CollectSuiteSceneNames(new[] { suite }))) { return SymphonyFramework.Utility.Awaitable.FromResult(false); }

            return SymphonyFramework.Utility.Awaitable.FromTask(
                _suiteService.LoadBlock(
                    suite.SuiteName,
                    SymphonyFramework.Utility.ObjectIdUtil.GetObjectId(suite),
                    suite.Entries,
                    progress,
                    token));
        }

        /// <summary>
        ///     Suiteの保持を解き、保持が残らないシーンだけをアンロードする。
        /// </summary>
        /// <param name="suite"> アンロードするSuiteアセット。 </param>
        /// <param name="progress"> Suite全体の進捗の通知先。 </param>
        /// <param name="token"> アンロード処理を中断するためのトークン。 </param>
        /// <returns> アンロードが必要なシーンをすべて処理できた場合はtrue。 </returns>
        /// <exception cref="ArgumentNullException"> suiteがnullの場合。 </exception>
        /// <exception cref="InvalidOperationException"> 同名の別アセットが追跡中、または同じSuiteがロード中の場合。 </exception>
        /// <exception cref="NotInitializedException"> Attaccaが未初期化の場合。 </exception>
        public static Awaitable<bool> UnloadAsync(
            SuiteAsset suite,
            IProgress<float> progress = null,
            CancellationToken token = default)
        {
            EnsureInitialized();

            // アンロードは既存の追跡だけを見るため、エントリの中身は要求しない。
            if (suite == null) { throw new ArgumentNullException(nameof(suite)); }

            if (IsAnyInCrossLoad(CollectSuiteSceneNames(new[] { suite }))) { return SymphonyFramework.Utility.Awaitable.FromResult(false); }

            return SymphonyFramework.Utility.Awaitable.FromTask(
                _suiteService.UnloadBlock(
                    suite.SuiteName,
                    SymphonyFramework.Utility.ObjectIdUtil.GetObjectId(suite),
                    progress,
                    token));
        }

        /// <summary>
        ///     Suiteが追跡中か確認する。
        /// </summary>
        /// <param name="suite"> 確認するSuiteアセット。 </param>
        /// <returns> 追跡中の場合はtrue。 </returns>
        /// <exception cref="ArgumentNullException"> suiteがnullの場合。 </exception>
        /// <exception cref="NotInitializedException"> Attaccaが未初期化の場合。 </exception>
        public static bool IsLoaded(SuiteAsset suite) => TryGetSuiteInfo(suite, out _);

        /// <summary>
        ///     Suiteの状態スナップショットを取得する。
        /// </summary>
        /// <param name="suite"> 取得するSuiteアセット。 </param>
        /// <param name="suiteInfo"> 取得できたスナップショット。 </param>
        /// <returns> 取得できた場合はtrue。同名の別アセットだけが追跡中の場合はfalse。 </returns>
        /// <exception cref="ArgumentNullException"> suiteがnullの場合。 </exception>
        /// <exception cref="NotInitializedException"> Attaccaが未初期化の場合。 </exception>
        public static bool TryGetSuiteInfo(SuiteAsset suite, out SuiteInfo suiteInfo)
        {
            EnsureInitialized();
            if (suite == null) { throw new ArgumentNullException(nameof(suite)); }

            // 名前だけで判定すると、同名の別アセットの状態を渡されたアセットのものとして返してしまう。
            if (!_suiteRegistry.TryGet(suite.SuiteName, out SuiteLoadEntity entity)
                || entity.AssetInstanceId != SymphonyFramework.Utility.ObjectIdUtil.GetObjectId(suite))
            {
                suiteInfo = default;
                return false;
            }

            return _suiteQuery.TryGetInfo(suite.SuiteName, out suiteInfo);
        }

        /// <summary>
        ///     Suite名から状態スナップショットを取得する。
        /// </summary>
        /// <param name="suiteName"> 取得するSuite名。 </param>
        /// <param name="suiteInfo"> 取得できたスナップショット。 </param>
        /// <returns> 取得できた場合はtrue。 </returns>
        /// <exception cref="NotInitializedException"> Attaccaが未初期化の場合。 </exception>
        public static bool TryGetSuiteInfo(string suiteName, out SuiteInfo suiteInfo)
        {
            EnsureInitialized();
            return _suiteQuery.TryGetInfo(suiteName, out suiteInfo);
        }

        /// <summary>
        ///     追跡中の全Suiteの状態スナップショットを取得する。
        /// </summary>
        /// <returns> Suite名のOrdinal順に並んだスナップショット。 </returns>
        /// <exception cref="NotInitializedException"> Attaccaが未初期化の場合。 </exception>
        public static IReadOnlyList<SuiteInfo> GetSuiteInfos()
        {
            EnsureInitialized();
            return _suiteQuery.GetInfos();
        }

        #endregion

        #region 内部処理

        private static SuiteRegistry _suiteRegistry;
        private static SuiteService _suiteService;
        private static SuiteQuery _suiteQuery;
        private static SuiteViewModel _suiteViewModel;

        /// <summary> Compositionが所有する現在のSuite ViewModel。 </summary>
        internal static SuiteViewModel CurrentSuiteViewModel => _suiteViewModel;

        /// <summary> シーンごとの保持元を持つ、現在のSuiteの追跡状態。未初期化の場合はnull。 </summary>
        internal static SuiteRegistry CurrentSuiteRegistry => _suiteRegistry;

        /// <summary> Suiteを扱う内部状態がそろっているか。 </summary>
        private static bool IsSuiteInitialized =>
            _suiteRegistry != null
            && _suiteService != null
            && _suiteQuery != null
            && _suiteViewModel != null;

        /// <summary>
        ///     現在のScene Load Serviceを土台に、Suiteを扱う内部状態を組み立てる。
        /// </summary>
        private static void InitializeSuite()
        {
            // Suite自身のアンロードはServiceを直接使うため、単体アンロードの保持判定を通らない。
            _suiteRegistry = new SuiteRegistry();
            _suiteService = new SuiteService(
                _suiteRegistry,
                new LoadServiceLoader(_service),
                new SuiteEntryReader());
            _suiteQuery = new SuiteQuery(_suiteRegistry, _suiteService);
            _suiteViewModel = new SuiteViewModel(_suiteQuery);
        }

        /// <summary>
        ///     Suiteの追跡状態を破棄する。
        /// </summary>
        private static void ResetSuiteState()
        {
            // 購読を先に解除してから保持情報を消し、Compositionの参照をすべて切る。
            _suiteViewModel?.Dispose();
            _suiteRegistry?.Clear();
            _suiteViewModel = null;
            _suiteQuery = null;
            _suiteService = null;
            _suiteRegistry = null;
        }

        /// <summary>
        ///     いずれかのSuiteが保持中のシーンか判定する。
        /// </summary>
        /// <param name="sceneName"> 判定するシーン名。 </param>
        /// <returns> 保持中の場合はtrue。 </returns>
        private static bool IsSceneHeldBySuite(string sceneName) =>
            _suiteRegistry != null && _suiteRegistry.IsHeldByAnyBlock(sceneName);

        /// <summary>
        ///     起動時にロードするSuiteが持つシーン名を集める。
        /// </summary>
        /// <param name="suites"> 起動時にロードするSuite。nullの要素は無視する。 </param>
        /// <returns> 重複を除いたシーン名。 </returns>
        internal static IReadOnlyCollection<string> CollectSuiteSceneNames(IReadOnlyList<SuiteAsset> suites)
        {
            HashSet<string> sceneNames = new(StringComparer.Ordinal);
            if (suites == null) { return sceneNames; }

            for (int i = 0; i < suites.Count; i++)
            {
                if (suites[i] == null) { continue; }

                IReadOnlyList<SuiteEntry> entries = suites[i].Entries;
                for (int j = 0; j < entries.Count; j++)
                {
                    if (entries[j] != null && !string.IsNullOrWhiteSpace(entries[j].SceneName))
                    {
                        sceneNames.Add(entries[j].SceneName);
                    }
                }
            }

            return sceneNames;
        }

        /// <summary>
        ///     起動時のSuiteを設定順にロードする。
        /// </summary>
        /// <param name="suites"> 起動時にロードするSuite。nullの要素は無視する。 </param>
        /// <param name="token"> ロードを中断するトークン。 </param>
        /// <returns> すべてロードできた場合はtrue。 </returns>
        /// <remarks>
        ///     ロードの失敗は例外を呼び出し元へ返さずログへ出し、falseを返す。中断だけは例外として伝える。
        ///     1件でも失敗した時点で残りのSuiteはロードしない。
        /// </remarks>
        internal static async Task<bool> LoadInitialSuitesAsync(
            IReadOnlyList<SuiteAsset> suites,
            CancellationToken token = default)
        {
            if (suites == null) { return true; }

            for (int i = 0; i < suites.Count; i++)
            {
                SuiteAsset suite = suites[i];
                if (suite == null) { continue; }

                try
                {
                    EnsureInitialized();
                    ValidateSuite(suite);

                    bool isLoaded = await _suiteService.LoadBlock(
                        suite.SuiteName,
                        SymphonyFramework.Utility.ObjectIdUtil.GetObjectId(suite),
                        suite.Entries,
                        null,
                        token);
                    if (!isLoaded) { return false; }
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    Logger.LogException(exception);
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        ///     ロード対象のSuiteが処理を開始できる内容か検証する。
        /// </summary>
        /// <param name="suite"> 検証するアセット。 </param>
        /// <exception cref="ArgumentNullException"> suiteがnullの場合。 </exception>
        /// <exception cref="ArgumentException"> エントリが1件も無い場合。 </exception>
        private static void ValidateSuite(SuiteAsset suite)
        {
            if (suite == null) { throw new ArgumentNullException(nameof(suite)); }

            // 空のSuiteはロードしても何も起きないため、開始前に呼び出し側へ知らせる。
            if (suite.Entries.Count == 0)
            {
                throw new ArgumentException(
                    $"Suite {suite.SuiteName} にエントリがありません。",
                    nameof(suite));
            }
        }

        #endregion
    }
}
