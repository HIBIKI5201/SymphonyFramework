using System.IO;

using SymphonyFramework.Core;

using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Frameworkのログファイルの場所と、開く操作を表示する。
    /// </summary>
    internal sealed class LogPanel : VisualElement
    {
        #region 外部向けAPI

        /// <summary>
        ///     パネルを構築し、表示中はファイルの有無を追う。
        /// </summary>
        internal LogPanel()
        {
            _logFilePath = EditorConstant.ResolveDebugLogFileAbsolutePath(Application.dataPath);

            VisualElement card = SymphonyTheme.CreateCard(
                AdministratorPanelCatalog.GetDisplayName(AdministratorPanelKindEnum.Log),
                DocumentPageEnum.Debug);
            Add(card);

            card.Add(AdministratorPanelUtility.CreateRow("ファイル出力", out _stateLabel));
            card.Add(AdministratorPanelUtility.CreateRow("場所", out Label pathLabel));
            pathLabel.text = _logFilePath;

            _openButton = SymphonyTheme.CreateButton("開く", () => EditorUtility.OpenWithDefaultApp(_logFilePath), true);
            _revealButton = SymphonyTheme.CreateButton("フォルダを表示", () => EditorUtility.RevealInFinder(_logFilePath));
            card.Add(SettingsPageUtility.CreateButtonRow(_openButton, _revealButton));

            Refresh();
            schedule.Execute(Refresh).Every(AdministratorPanelUtility.REFRESH_INTERVAL_MS);
        }

        #endregion

        #region 内部処理

        private readonly string _logFilePath;
        private readonly Label _stateLabel;
        private readonly Button _openButton;
        private readonly Button _revealButton;

        /// <summary>
        ///     ファイル出力の状態と、開けるかどうかを表示へ反映する。
        /// </summary>
        private void Refresh()
        {
            bool exists = File.Exists(_logFilePath);
            _stateLabel.text = AdministratorPanelUtility.ToStateText(SymphonyFramework.Editor.Debugger.DebugLogFileWriter.IsFileLoggingEnabled)
                + (exists ? string.Empty : "（まだファイルがありません）");
            _openButton.SetEnabled(exists);
            _revealButton.SetEnabled(exists);
        }

        #endregion
    }
}
