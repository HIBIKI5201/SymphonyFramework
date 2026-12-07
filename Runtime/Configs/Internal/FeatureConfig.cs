using UnityEngine;

namespace SymphonyFramework.Config
{
    /// <summary>
    ///     セットアップで選択したRuntimeモジュールの有効状態を保持する。
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         新規に生成したアセットは全モジュール無効、セットアップ未完了の状態で始まる。
    ///         既存プロジェクトの更新時は、Editorの初期化が全モジュール有効・セットアップ完了へ書き換える。
    ///     </para>
    ///     <para>
    ///         利用側コードへ設定型を公開せず、セットアップウィンドウとProject Settingsからだけ編集する。
    ///     </para>
    /// </remarks>
    internal sealed class FeatureConfig : ScriptableObject
    {
        #region 外部向けAPI

        /// <summary> セットアップウィンドウで選択を適用済みならtrue。 </summary>
        public bool IsSetupCompleted => _isSetupCompleted;

        /// <summary> セットアップ完了フラグのシリアライズフィールド名。Editorからの書き込みに使う。 </summary>
        internal const string SETUP_COMPLETED_FIELD = nameof(_isSetupCompleted);

        /// <summary>
        ///     指定モジュールが有効かを返す。
        /// </summary>
        /// <param name="kind"> 対象のモジュール。 </param>
        /// <returns> 有効な場合はtrue。 </returns>
        public bool IsEnabled(FeatureKindEnum kind)
        {
            return kind switch
            {
                FeatureKindEnum.Manuscript => _manuscript,
                FeatureKindEnum.Fermata => _fermata,
                FeatureKindEnum.Partitura => _partitura,
                FeatureKindEnum.Attacca => _attacca,
                FeatureKindEnum.Suite => _suite,
                FeatureKindEnum.Sonority => _sonority,
                FeatureKindEnum.DebugHUD => _debugHUD,
                _ => false,
            };
        }

        /// <summary>
        ///     指定モジュールの有効状態を保持するシリアライズフィールド名を返す。
        /// </summary>
        /// <param name="kind"> 対象のモジュール。 </param>
        /// <returns> フィールド名。 </returns>
        internal static string GetFieldName(FeatureKindEnum kind)
        {
            return kind switch
            {
                FeatureKindEnum.Manuscript => nameof(_manuscript),
                FeatureKindEnum.Fermata => nameof(_fermata),
                FeatureKindEnum.Partitura => nameof(_partitura),
                FeatureKindEnum.Attacca => nameof(_attacca),
                FeatureKindEnum.Suite => nameof(_suite),
                FeatureKindEnum.Sonority => nameof(_sonority),
                FeatureKindEnum.DebugHUD => nameof(_debugHUD),
                _ => throw new System.ArgumentOutOfRangeException(nameof(kind), kind, null),
            };
        }

        #endregion

        #region 内部処理

        [SerializeField, Tooltip("セーブデータ管理（Manuscript）を初期化するか。")]
        private bool _manuscript;

        [SerializeField, Tooltip("ポーズ管理（Fermata）を初期化するか。")]
        private bool _fermata;

        [SerializeField, Tooltip("サービス共有（Partitura）を初期化するか。")]
        private bool _partitura;

        [SerializeField, Tooltip("シーン遷移（Attacca）を初期化するか。")]
        private bool _attacca;

        [SerializeField, Tooltip("シーンブロック（Suite）を初期化するか。Attaccaを必要とする。")]
        private bool _suite;

        [SerializeField, Tooltip("オーディオ（Sonority）を初期化するか。")]
        private bool _sonority;

        [SerializeField, Tooltip("デバッグ用HUDを初期化するか。")]
        private bool _debugHUD;

        [SerializeField, Tooltip("セットアップウィンドウで選択を適用済みか。")]
        private bool _isSetupCompleted;

        #endregion
    }
}
