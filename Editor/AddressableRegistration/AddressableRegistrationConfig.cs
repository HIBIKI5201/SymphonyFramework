using System;
using System.Collections.Generic;
using System.Linq;

using SymphonyFramework.Core;

using UnityEditor;

using UnityEngine;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Addressablesへ自動登録するフォルダを保持する。
    /// </summary>
    [FilePath(
        EditorConstant.PROJECT_SETTING_FILE_PATH + nameof(AddressableRegistrationConfig) + ".asset",
        FilePathAttribute.Location.ProjectFolder)]
    internal sealed class AddressableRegistrationConfig : ScriptableSingleton<AddressableRegistrationConfig>
    {
        #region 外部向けAPI

        /// <summary> 自動登録の対象フォルダ1件。 </summary>
        [Serializable]
        internal sealed class FolderSetting
        {
            /// <summary> 対象フォルダ。GUIDで覚えるため、移動や改名をしても対象のままになる。 </summary>
            [Tooltip("配下のアセットを自動登録するフォルダ。")]
            public DefaultAsset Folder;

            /// <summary> 登録するアセットへ付けるラベル。空なら <see cref="DEFAULT_LABEL" /> を使う。 </summary>
            [Tooltip("登録するアセットへ付けるラベル。空の場合はSymphonyFrameworkを使います。")]
            public string Label = DEFAULT_LABEL;
        }

        /// <summary> ラベルの既定値。 </summary>
        internal const string DEFAULT_LABEL = Constant.SYMPHONY_FRAMEWORK;

        /// <summary> 自動登録を行うか。 </summary>
        internal bool IsEnabled => _isEnabled;

        /// <summary> 対象フォルダのパスとラベル。フォルダが未設定の行は含まない。 </summary>
        internal IReadOnlyList<(string Path, string Label)> Folders => (_folders ?? Array.Empty<FolderSetting>())
            .Where(setting => setting?.Folder != null)
            .Select(setting => (
                AssetDatabase.GetAssetPath(setting.Folder),
                string.IsNullOrWhiteSpace(setting.Label) ? DEFAULT_LABEL : setting.Label.Trim()))
            .Where(folder => AssetDatabase.IsValidFolder(folder.Item1))
            .ToArray();

        /// <summary>
        ///     Project Settingsで編集した値を保存する。
        /// </summary>
        internal void SaveSettings() => Save(true);

        #endregion

        #region 内部処理

        [SerializeField, Tooltip("対象フォルダの配下をAddressablesへ自動登録する。")]
        private bool _isEnabled;

        [SerializeField, Tooltip("自動登録の対象フォルダ。")]
        private FolderSetting[] _folders = Array.Empty<FolderSetting>();

        #endregion
    }
}
