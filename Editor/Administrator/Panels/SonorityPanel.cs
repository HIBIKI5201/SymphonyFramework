using System.Collections.Generic;
using System.Text;

using SymphonyFramework.Config;
using SymphonyFramework.SonorityModule;

using UnityEditor;
using UnityEngine.UIElements;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     AudioConfigに登録したオーディオグループと、現在の音量を表示する。
    /// </summary>
    /// <remarks> 音量の設定はAudioConfigで行う。このパネルは表示だけを担う。 </remarks>
    internal sealed class SonorityPanel : VisualElement
    {
        #region 外部向けAPI

        /// <summary> グループ一覧の要素名。テストから参照する。 </summary>
        internal const string GROUP_LIST_NAME = "sonority-groups";

        /// <summary>
        ///     パネルを構築し、表示中は音量の変化を追う。
        /// </summary>
        internal SonorityPanel()
        {
            VisualElement card = SymphonyTheme.CreateCard(
                AdministratorPanelCatalog.GetDisplayName(AdministratorPanelKindEnum.Sonority),
                DocumentPageEnum.Sonority);
            Add(card);

            card.Add(AdministratorPanelUtility.CreateRow("状態", out _stateLabel));
            card.Add(AdministratorPanelUtility.CreateRow("Audio Mixer", out _mixerLabel));

            _groups = new VisualElement { name = GROUP_LIST_NAME };
            _groups.AddToClassList("symphony-list");
            card.Add(_groups);

            Refresh();
            schedule.Execute(Refresh).Every(AdministratorPanelUtility.REFRESH_INTERVAL_MS);
        }

        #endregion

        #region 内部処理

        private readonly Label _stateLabel;
        private readonly Label _mixerLabel;
        private readonly VisualElement _groups;
        private string _snapshot;

        /// <summary>
        ///     設定と音量を読み直し、変わった場合だけ一覧を作り直す。
        /// </summary>
        private void Refresh()
        {
            _stateLabel.text = EditorApplication.isPlaying
                ? (Sonority.IsInitialized ? "初期化済み" : "未初期化")
                : "Play Mode外";

            // 画面を開いただけで設定アセットの生成を始めず、取得できたものだけを表示する。
            AudioConfig config = ConfigProvider.GetConfig<AudioConfig>();
            List<(string name, string volume)> rows = new();
            if (config != null && config.AudioGroupSettingList != null)
            {
                foreach (AudioConfig.AudioGroupConfig group in config.AudioGroupSettingList)
                {
                    if (group == null) { continue; }

                    rows.Add((group.AudioGroupName, ReadVolume(config, group.ExposedVolumeParameterName)));
                }
            }

            StringBuilder builder = new();
            builder.Append(config == null ? "<null>" : config.AudioMixer != null ? config.AudioMixer.name : "<none>");
            foreach ((string name, string volume) row in rows) { builder.Append('|').Append(row.name).Append('=').Append(row.volume); }

            string snapshot = builder.ToString();
            if (snapshot == _snapshot) { return; }

            _snapshot = snapshot;
            _groups.Clear();

            if (config == null)
            {
                _mixerLabel.text = "AudioConfig がまだ生成されていません";
                return;
            }

            _mixerLabel.text = config.AudioMixer != null ? config.AudioMixer.name : "未設定";
            if (rows.Count == 0)
            {
                _groups.Add(SymphonyTheme.CreateHelp("オーディオグループが登録されていません。"));
                return;
            }

            foreach ((string name, string volume) row in rows)
            {
                _groups.Add(AdministratorPanelUtility.CreateRow(
                    string.IsNullOrEmpty(row.name) ? "（名前なし）" : row.name,
                    out Label value));
                value.text = row.volume;
            }
        }

        /// <summary>
        ///     公開パラメーターの現在値をdBで返す。
        /// </summary>
        private static string ReadVolume(AudioConfig config, string parameterName)
        {
            if (config.AudioMixer == null || string.IsNullOrEmpty(parameterName)) { return "—"; }

            return config.AudioMixer.GetFloat(parameterName, out float value)
                ? $"{value:0.0} dB（{parameterName}）"
                : $"取得できません（{parameterName}）";
        }

        #endregion
    }
}
