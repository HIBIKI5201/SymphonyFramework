using System;
using System.Collections.Generic;

using SymphonyFramework.SuiteModule;

namespace SymphonyFramework.AttaccaModule
{
    /// <summary>
    ///     進行中の切り替え1件の対象と状態を保持する。
    /// </summary>
    internal sealed class CrossLoadEntity
    {
        #region 外部向けAPI

        /// <summary>
        ///     開始時点で確定した対象を指定して生成する。
        /// </summary>
        /// <param name="order"> アンロードとロードの順序。 </param>
        /// <param name="isStaged"> 利用側が段階ごとに進める場合はtrue。 </param>
        /// <param name="previousActiveSceneName"> 切り替え前のActive Scene名。 </param>
        /// <param name="previousSuite"> 片付けるSuite。シーンからの切り替えか、未追跡の場合はnull。 </param>
        /// <param name="nextSuite"> ロードするSuite。シーンへの切り替えの場合はnull。 </param>
        /// <param name="fromSceneNames"> 前のシーン名。 </param>
        /// <param name="toScenes"> 次のシーンと優先度。依存順。1件以上であること。 </param>
        /// <param name="removedSceneNames"> 前のシーンのうち、実際に消すシーン名。 </param>
        /// <param name="addedSceneNames"> 次のシーンのうち、この切り替えでロードするシーン名。 </param>
        /// <param name="isNextAlreadyLoaded"> 次の対象が、切り替え前からロード済みだった場合はtrue。 </param>
        internal CrossLoadEntity(
            CrossLoadOrderEnum order,
            bool isStaged,
            string previousActiveSceneName,
            SuiteLoadEntity previousSuite,
            SuiteLoadEntity nextSuite,
            IReadOnlyList<string> fromSceneNames,
            IReadOnlyList<Movimento> toScenes,
            IReadOnlyList<string> removedSceneNames,
            IReadOnlyList<string> addedSceneNames,
            bool isNextAlreadyLoaded)
        {
            Order = order;
            IsStaged = isStaged;
            PreviousActiveSceneName = previousActiveSceneName;
            PreviousSuite = previousSuite;
            NextSuite = nextSuite;
            FromSceneNames = fromSceneNames;
            ToScenes = toScenes;
            RemovedSceneNames = removedSceneNames;
            AddedSceneNames = addedSceneNames;
            IsNextAlreadyLoaded = isNextAlreadyLoaded;

            string[] toSceneNames = new string[toScenes.Count];
            for (int i = 0; i < toScenes.Count; i++) { toSceneNames[i] = toScenes[i].SceneName; }

            ToSceneNames = Array.AsReadOnly(toSceneNames);
        }

        /// <summary> アンロードとロードの順序。 </summary>
        internal CrossLoadOrderEnum Order { get; }

        /// <summary> 利用側が段階ごとに進めるか。 </summary>
        internal bool IsStaged { get; }

        /// <summary> 切り替え前のActive Scene名。 </summary>
        internal string PreviousActiveSceneName { get; }

        /// <summary> 片付けるSuite。無い場合はnull。 </summary>
        internal SuiteLoadEntity PreviousSuite { get; }

        /// <summary> ロードするSuite。無い場合はnull。 </summary>
        internal SuiteLoadEntity NextSuite { get; }

        /// <summary> 前のシーン名。 </summary>
        internal IReadOnlyList<string> FromSceneNames { get; }

        /// <summary> 次のシーンと優先度。依存順。 </summary>
        internal IReadOnlyList<Movimento> ToScenes { get; }

        /// <summary> 次のシーン名。依存順。 </summary>
        internal IReadOnlyList<string> ToSceneNames { get; }

        /// <summary> 前のシーンのうち、実際に消すシーン名。 </summary>
        internal IReadOnlyList<string> RemovedSceneNames { get; }

        /// <summary> 次のシーンのうち、この切り替えでロードするシーン名。 </summary>
        internal IReadOnlyList<string> AddedSceneNames { get; }

        /// <summary> 次の対象が、切り替え前からロード済みだったか。 </summary>
        internal bool IsNextAlreadyLoaded { get; }

        /// <summary> 切り替えの段階。 </summary>
        internal StrettoStateEnum State { get; private set; }

        /// <summary> 0から1の範囲に正規化された、次のシーンのロード進捗。 </summary>
        internal float Progress { get; private set; }

        /// <summary> 用意している間に取り消しを求められたか。 </summary>
        internal bool IsCancelRequested { get; private set; }

        /// <summary>
        ///     切り替えの段階を進める。
        /// </summary>
        /// <param name="state"> 次の段階。 </param>
        internal void ChangeState(StrettoStateEnum state) => State = state;

        /// <summary>
        ///     用意が終わったら片付けるよう記録する。
        /// </summary>
        internal void RequestCancel() => IsCancelRequested = true;

        /// <summary>
        ///     進捗を更新する。
        /// </summary>
        /// <param name="value"> 次のシーンのロード進捗。 </param>
        /// <returns> 値が変化した場合はtrue。 </returns>
        internal bool ReportProgress(float value)
        {
            float normalized = Math.Max(0f, Math.Min(1f, value));
            if (Progress == normalized) { return false; }

            Progress = normalized;
            return true;
        }

        /// <summary>
        ///     前後どちらかの対象に含まれるシーンか判定する。
        /// </summary>
        /// <param name="sceneName"> 判定するシーン名。 </param>
        /// <returns> 含まれる場合はtrue。 </returns>
        internal bool Contains(string sceneName) =>
            Contains(FromSceneNames, sceneName) || Contains(ToSceneNames, sceneName);

        /// <summary>
        ///     実際に消すシーンか判定する。
        /// </summary>
        /// <param name="sceneName"> 判定するシーン名。 </param>
        /// <returns> 消すシーンの場合はtrue。 </returns>
        internal bool IsRemoved(string sceneName) => Contains(RemovedSceneNames, sceneName);

        #endregion

        #region 内部処理

        /// <summary>
        ///     一覧にシーン名が含まれるか判定する。
        /// </summary>
        /// <param name="sceneNames"> 探す一覧。 </param>
        /// <param name="sceneName"> 探すシーン名。 </param>
        /// <returns> 含まれる場合はtrue。 </returns>
        private static bool Contains(IReadOnlyList<string> sceneNames, string sceneName)
        {
            for (int i = 0; i < sceneNames.Count; i++)
            {
                if (string.Equals(sceneNames[i], sceneName, StringComparison.Ordinal)) { return true; }
            }

            return false;
        }

        #endregion
    }
}
