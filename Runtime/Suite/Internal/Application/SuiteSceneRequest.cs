namespace SymphonyFramework.SuiteModule
{
    /// <summary>
    ///     Suiteが1つのシーンのロードを求めるときの、シーン名と優先度の組。
    /// </summary>
    /// <remarks> シーン操作を行うモジュールの型へは、Infrastructureの実装が変換する。 </remarks>
    internal readonly struct SuiteSceneRequest
    {
        #region 外部向けAPI

        /// <summary>
        ///     シーン名と優先度を指定して生成する。
        /// </summary>
        /// <param name="sceneName"> ロードするシーン名。 </param>
        /// <param name="priority"> Active Scene選択の優先度。 </param>
        internal SuiteSceneRequest(string sceneName, int priority)
        {
            SceneName = sceneName;
            Priority = priority;
        }

        /// <summary> ロードするシーン名。 </summary>
        internal string SceneName { get; }

        /// <summary> Active Scene選択の優先度。 </summary>
        internal int Priority { get; }

        #endregion
    }
}
