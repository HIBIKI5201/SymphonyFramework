using System.Collections.Generic;
using System.Text;

using SymphonyFramework.Config;

using UnityEngine.UIElements;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     セットアップで選んだ機能の一覧と、セットアップウィンドウへの導線を表示する。
    /// </summary>
    internal sealed class FeaturesPanel : VisualElement
    {
        #region 外部向けAPI

        /// <summary>
        ///     パネルを構築し、表示中は選択の変化を追う。
        /// </summary>
        internal FeaturesPanel()
        {
            VisualElement card = SymphonyTheme.CreateCard(
                AdministratorPanelCatalog.GetDisplayName(AdministratorPanelKindEnum.Features),
                DocumentPageEnum.EditorTools);
            Add(card);

            card.Add(SymphonyTheme.CreateHelp("Play開始時に初期化するモジュールと、Editor機能の有効状態です。"));

            foreach (FeatureKindEnum kind in FeatureSelection.AllKinds)
            {
                card.Add(AdministratorPanelUtility.CreateRow(kind.ToString(), out Label value));
                _featureLabels[kind] = value;
            }

            foreach (EditorFeatureKindEnum kind in EditorFeatureUtility.AllKinds)
            {
                card.Add(AdministratorPanelUtility.CreateRow(kind.ToString(), out Label value));
                _editorFeatureLabels[kind] = value;
            }

            card.Add(SettingsPageUtility.CreateButtonRow(
                SymphonyTheme.CreateButton("セットアップを開く", SetupWindow.ShowWindow, true)));

            Refresh();
            schedule.Execute(Refresh).Every(AdministratorPanelUtility.REFRESH_INTERVAL_MS);
        }

        #endregion

        #region 内部処理

        private readonly Dictionary<FeatureKindEnum, Label> _featureLabels = new();
        private readonly Dictionary<EditorFeatureKindEnum, Label> _editorFeatureLabels = new();
        private string _snapshot;

        /// <summary>
        ///     現在の選択を読み直し、変わった場合だけ表示を更新する。
        /// </summary>
        private void Refresh()
        {
            FeatureSelection selection = FeatureSelection.FromConfig(FeatureSetupInitializer.LoadConfig());
            StringBuilder builder = new();
            foreach (FeatureKindEnum kind in FeatureSelection.AllKinds) { builder.Append(selection.IsEnabled(kind) ? '1' : '0'); }
            foreach (EditorFeatureKindEnum kind in EditorFeatureUtility.AllKinds) { builder.Append(EditorFeatureUtility.IsEnabled(kind) ? '1' : '0'); }

            string snapshot = builder.ToString();
            if (snapshot == _snapshot) { return; }

            _snapshot = snapshot;
            foreach (KeyValuePair<FeatureKindEnum, Label> pair in _featureLabels)
            {
                pair.Value.text = AdministratorPanelUtility.ToStateText(selection.IsEnabled(pair.Key));
            }

            foreach (KeyValuePair<EditorFeatureKindEnum, Label> pair in _editorFeatureLabels)
            {
                pair.Value.text = AdministratorPanelUtility.ToStateText(EditorFeatureUtility.IsEnabled(pair.Key));
            }
        }

        #endregion
    }
}
