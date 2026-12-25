using System.Collections.Generic;
using SymphonyFramework.SuiteModule;
using UnityEngine;

namespace SymphonyFramework.Config
{
    /// <summary>
    ///     シーン管理の設定を保持する。
    /// </summary>
    /// <remarks>
    ///     利用側コードへ設定型を公開せず、InspectorとProject Settingsだけを編集経路とする。
    /// </remarks>
    internal sealed class SceneLoadConfig : ScriptableObject
    {
        #region 外部向けAPI

        /// <summary> 再生開始時にシーンを整理して初期シーンをロードするかを示す。 </summary>
        public bool IsResetAndLoadOnPlay => _isResetAndLoadOnPlay;

        /// <summary> 起動時にロードするシーン名の一覧。 </summary>
        public IReadOnlyList<string> InitializeSceneList => _initializeSceneList;

        /// <summary> 起動時のシーン整理でアンロードしないシーン名の一覧。 </summary>
        public IReadOnlyList<string> ResetIgnoreSceneList => _resetIgnoreSceneList;

        /// <summary> 起動時に初期シーンの後でロードするSuiteの一覧。 </summary>
        public IReadOnlyList<SuiteAsset> InitializeSuiteList => _initializeSuiteList;

        #endregion

        #region 内部処理

        [SerializeField, Tooltip("エディタでの再生時にシーンをリセットしてロードを実行するか")]
        private bool _isResetAndLoadOnPlay;

        [SerializeField, Tooltip("初期化時にロードするシーン")]
        private string[] _initializeSceneList;
        [SerializeField, Tooltip("リセットしてもアンロードされないシーン")]
        private string[] _resetIgnoreSceneList;
        [SerializeField, Tooltip("初期化時に初期シーンの後でロードするSuite")]
        private SuiteAsset[] _initializeSuiteList;

        #endregion
    }
}
