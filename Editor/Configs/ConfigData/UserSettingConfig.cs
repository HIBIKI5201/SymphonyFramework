using System;
using System.Collections.Generic;

using SymphonyFramework.Core;

using UnityEditor;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     開発者ごとのFramework設定を保持する。
    /// </summary>
    [FilePath(
        EditorConstant.USER_SETTING_FILE_PATH + nameof(UserSettingConfig) + ".asset",
        FilePathAttribute.Location.ProjectFolder)]
    // 6.x の名前（SymphonyFrameWork.Editor）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Editor",
        sourceAssembly: "SymphonyFrameWork.Editor",
        sourceClassName: "SymphonyUserSettingConfig")]
    public sealed class UserSettingConfig : ScriptableSingleton<UserSettingConfig>
    {
        #region 外部向けAPI

        /// <summary> Framework配下のアセット移動に対する保護モード。 </summary>
        public AssetProtectionModeEnum AssetProtectionMode
        {
            get => _assetProtectionMode;
            set
            {
                _assetProtectionMode = value;
                Save();
            }
        }

        /// <summary> Partituraへのインスタンス登録ログを出力するか。 </summary>
        public bool IsPartituraRegisterLogEnabled
        {
            get => _isServiceLocatorSetInstanceLogEnabled;
            set
            {
                _isServiceLocatorSetInstanceLogEnabled = value;
                Save();
            }
        }

        /// <summary> Partituraからのインスタンス取得ログを出力するか。 </summary>
        public bool IsPartituraGetLogEnabled
        {
            get => _isServiceLocatorGetInstanceLogEnabled;
            set
            {
                _isServiceLocatorGetInstanceLogEnabled = value;
                Save();
            }
        }

        /// <summary> Partituraからのインスタンス破棄ログを出力するか。 </summary>
        public bool IsPartituraUnregisterLogEnabled
        {
            get => _isServiceLocatorDestroyInstanceLogEnabled;
            set
            {
                _isServiceLocatorDestroyInstanceLogEnabled = value;
                Save();
            }
        }

        /// <summary> 非接続で編集したセーブデータを、Play Mode突入時に保存先へ書き出すか。 </summary>
        public bool IsSaveDataPlayModeCarryOverEnabled
        {
            get => _isSaveDataPlayModeCarryOverEnabled;
            set
            {
                _isSaveDataPlayModeCarryOverEnabled = value;
                Save();
            }
        }

        /// <summary> Administratorのパネル表示が変わったときに通知する。 </summary>
        internal static event Action OnAdministratorPanelVisibilityChanged;

        /// <summary>
        ///     Administratorでパネルを表示するかを返す。既定は表示。
        /// </summary>
        /// <param name="kind"> 対象のパネル。 </param>
        /// <returns> 表示する場合はtrue。 </returns>
        internal bool IsAdministratorPanelVisible(AdministratorPanelKindEnum kind) =>
            !_hiddenAdministratorPanels.Contains(kind.ToString());

        /// <summary>
        ///     Administratorでパネルを表示するかを保存する。
        /// </summary>
        /// <param name="kind"> 対象のパネル。 </param>
        /// <param name="isVisible"> 表示する場合はtrue。 </param>
        internal void SetAdministratorPanelVisible(AdministratorPanelKindEnum kind, bool isVisible)
        {
            SetAdministratorPanelsVisible(new[] { kind }, isVisible);
        }

        /// <summary>
        ///     複数パネルの表示をまとめて保存し、通知を1回にする。
        /// </summary>
        /// <param name="kinds"> 対象のパネル。 </param>
        /// <param name="isVisible"> 表示する場合はtrue。 </param>
        internal void SetAdministratorPanelsVisible(IEnumerable<AdministratorPanelKindEnum> kinds, bool isVisible)
        {
            if (kinds == null) { throw new ArgumentNullException(nameof(kinds)); }

            bool isChanged = false;
            foreach (AdministratorPanelKindEnum kind in kinds)
            {
                // 名前で保存するため、enumへ値を足しても既存の保存内容がずれない。
                string key = kind.ToString();
                bool isHidden = _hiddenAdministratorPanels.Contains(key);
                if (isVisible && isHidden)
                {
                    _hiddenAdministratorPanels.Remove(key);
                    isChanged = true;
                }
                else if (!isVisible && !isHidden)
                {
                    _hiddenAdministratorPanels.Add(key);
                    isChanged = true;
                }
            }

            if (!isChanged) { return; }

            Save();
            OnAdministratorPanelVisibilityChanged?.Invoke();
        }

        #endregion

        #region 内部処理

        [SerializeField, Tooltip("Framework配下のアセット移動に対する保護モード。")]
        private AssetProtectionModeEnum _assetProtectionMode = AssetProtectionModeEnum.Enabled;

        // 保存済みの UserSettings を読めるよう、シリアライズ名は 6.x の名前のまま残す。
        [SerializeField, Tooltip("Partituraへのインスタンス登録ログを出力するか。")]
        private bool _isServiceLocatorSetInstanceLogEnabled = true;

        [SerializeField, Tooltip("Partituraからのインスタンス取得ログを出力するか。")]
        private bool _isServiceLocatorGetInstanceLogEnabled;

        [SerializeField, Tooltip("Partituraからのインスタンス破棄ログを出力するか。")]
        private bool _isServiceLocatorDestroyInstanceLogEnabled = true;

        [SerializeField, Tooltip("非接続で編集したセーブデータをPlay Modeへ持ち越すか。")]
        private bool _isSaveDataPlayModeCarryOverEnabled;

        // 既定は全パネル表示のため、隠したパネルだけを名前で持つ。
        [SerializeField, Tooltip("Symphony Administratorで非表示にしているパネル。")]
        private List<string> _hiddenAdministratorPanels = new();

        /// <summary>
        ///     現在の設定値をUserSettingsへ保存する。
        /// </summary>
        private void Save() => Save(true);

        #endregion
    }
}
