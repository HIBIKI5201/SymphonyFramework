using SymphonyFramework.Core;

using UnityEditor;
using UnityEngine.UIElements;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     ビルド前検証の有効状態と、手動検証の操作を表示する。
    /// </summary>
    internal sealed class BuildValidationPanel : VisualElement
    {
        #region 外部向けAPI

        /// <summary> UXML検証のメニューパス。 </summary>
        internal const string VALIDATE_UXML_MENU = Constant.TOOL_MENU_PATH + "Build Validation/Validate UXML Dependencies";

        /// <summary> フォント検証のメニューパス。 </summary>
        internal const string VALIDATE_FONTS_MENU = Constant.TOOL_MENU_PATH + "Build Validation/Validate Fonts";

        /// <summary>
        ///     パネルを構築し、表示中は設定の変化を追う。
        /// </summary>
        internal BuildValidationPanel()
        {
            VisualElement card = SymphonyTheme.CreateCard(
                AdministratorPanelCatalog.GetDisplayName(AdministratorPanelKindEnum.BuildValidation),
                DocumentPageEnum.BuildValidation);
            Add(card);

            card.Add(AdministratorPanelUtility.CreateRow("ビルド時のUXML検証", out _uxmlLabel));
            card.Add(AdministratorPanelUtility.CreateRow("ビルド時のフォント検証", out _fontLabel));

            // 手動検証はビルド時の有効設定にかかわらず実行できる。処理はメニューと共通にする。
            card.Add(SettingsPageUtility.CreateButtonRow(
                SymphonyTheme.CreateButton("UXMLを検証", () => EditorApplication.ExecuteMenuItem(VALIDATE_UXML_MENU)),
                SymphonyTheme.CreateButton("フォントを検証", () => EditorApplication.ExecuteMenuItem(VALIDATE_FONTS_MENU))));

            Refresh();
            schedule.Execute(Refresh).Every(AdministratorPanelUtility.REFRESH_INTERVAL_MS);
        }

        #endregion

        #region 内部処理

        private readonly Label _uxmlLabel;
        private readonly Label _fontLabel;

        /// <summary>
        ///     現在の設定を表示へ反映する。
        /// </summary>
        private void Refresh()
        {
            BuildValidationConfig config = BuildValidationConfig.instance;
            _uxmlLabel.text = AdministratorPanelUtility.ToStateText(config.IsUxmlValidationOnBuild);
            _fontLabel.text = AdministratorPanelUtility.ToStateText(config.IsFontValidationOnBuild);
        }

        #endregion
    }
}
