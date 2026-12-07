using System.Linq;

using UnityEngine.UIElements;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Asset Store Tools Packagerの設定済みパスと、ウィンドウへの導線を表示する。
    /// </summary>
    internal sealed class AssetStoreToolsPackagerPanel : VisualElement
    {
        #region 外部向けAPI

        /// <summary>
        ///     パネルを構築し、表示中は設定の変化を追う。
        /// </summary>
        internal AssetStoreToolsPackagerPanel()
        {
            VisualElement card = SymphonyTheme.CreateCard(
                AdministratorPanelCatalog.GetDisplayName(AdministratorPanelKindEnum.AssetStoreToolsPackager),
                DocumentPageEnum.AssetStoreToolsPackager);
            Add(card);

            card.Add(AdministratorPanelUtility.CreateRow("Asset Store Tools Path", out _toolsPathLabel));
            card.Add(AdministratorPanelUtility.CreateRow("Exported Packages Path", out _exportPathLabel));
            card.Add(AdministratorPanelUtility.CreateRow("Export Pipelines", out _pipelineLabel));
            card.Add(SettingsPageUtility.CreateButtonRow(
                SymphonyTheme.CreateButton("ウィンドウを開く", AssetStoreToolsPackageWindow.ShowWindow, true)));

            Refresh();
            schedule.Execute(Refresh).Every(AdministratorPanelUtility.REFRESH_INTERVAL_MS);
        }

        #endregion

        #region 内部処理

        private readonly Label _toolsPathLabel;
        private readonly Label _exportPathLabel;
        private readonly Label _pipelineLabel;

        /// <summary>
        ///     現在の設定を表示へ反映する。
        /// </summary>
        private void Refresh()
        {
            _toolsPathLabel.text = ToPathText(AssetStoreToolsPackagerData.AssetStoreToolsPath);
            _exportPathLabel.text = ToPathText(AssetStoreToolsPackagerData.ExportedPackagesPath);
            int count = AssetStoreToolsPackagerData.Pipelines.Count(pipeline => pipeline != null);
            _pipelineLabel.text = count == 0 ? "未設定" : $"{count}件";
        }

        /// <summary>
        ///     未設定のパスを分かる表記にする。
        /// </summary>
        private static string ToPathText(string path) => string.IsNullOrEmpty(path) ? "未設定" : path;

        #endregion
    }
}
