using UnityEngine.UIElements;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Framework配下のアセット保護の現在のモードを表示する。
    /// </summary>
    internal sealed class AssetProtectionPanel : VisualElement
    {
        #region 外部向けAPI

        /// <summary>
        ///     パネルを構築し、表示中はモードの変化を追う。
        /// </summary>
        internal AssetProtectionPanel()
        {
            VisualElement card = SymphonyTheme.CreateCard(
                AdministratorPanelCatalog.GetDisplayName(AdministratorPanelKindEnum.AssetProtection),
                DocumentPageEnum.EditorTools);
            Add(card);

            card.Add(AdministratorPanelUtility.CreateRow("モード", out _modeLabel));
            _description = SymphonyTheme.CreateHelp(string.Empty);
            card.Add(_description);

            Refresh();
            schedule.Execute(Refresh).Every(AdministratorPanelUtility.REFRESH_INTERVAL_MS);
        }

        /// <summary>
        ///     モードの説明を返す。
        /// </summary>
        /// <param name="mode"> 対象のモード。 </param>
        /// <returns> 説明文。 </returns>
        internal static string Describe(AssetProtectionModeEnum mode) => mode switch
        {
            AssetProtectionModeEnum.Enabled => "Framework配下のアセットの移動・削除を元に戻します。",
            AssetProtectionModeEnum.Warning => "Framework配下のアセットを移動・削除すると警告を出します。",
            _ => "保護しません。",
        };

        #endregion

        #region 内部処理

        private readonly Label _modeLabel;
        private readonly Label _description;

        /// <summary>
        ///     現在のモードを表示へ反映する。
        /// </summary>
        private void Refresh()
        {
            AssetProtectionModeEnum mode = UserSettingConfig.instance.AssetProtectionMode;
            _modeLabel.text = mode.ToString();
            _description.text = Describe(mode);
        }

        #endregion
    }
}
