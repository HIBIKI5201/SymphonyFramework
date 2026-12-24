using System;
using System.Collections.Generic;
using System.Linq;

using SymphonyFramework.Debugger;

using UnityEngine;
using UnityEngine.Audio;


using SymphonyFramework.Config;
using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.SonorityModule
{
    /// <summary>
    ///     ConfigからAudioSourceを構築し、音量をAudioMixerへ反映する。
    /// </summary>
    /// <remarks>
    ///     グループは<see cref="GroupRegistry"/>、所有オブジェクトは<see cref="ISourceHost"/>へ委譲する。
    /// </remarks>
    internal sealed class SonorityService
    {
        #region 外部向けAPI

        /// <summary>
        ///     Config、グループの保持先、AudioSourceの生成先を指定して生成する。
        /// </summary>
        /// <param name="config"> オーディオミキサーとグループ設定。 </param>
        /// <param name="registry"> グループを所有するレジストリ。 </param>
        /// <param name="audioSourceHost"> AudioSourceの生成と解放を担う所有者。 </param>
        internal SonorityService(
            AudioConfig config,
            GroupRegistry registry,
            ISourceHost audioSourceHost)
        {
            // Configは未割り当て状態の診断に使うため許容し、必須の協調先だけを生成時に検証する。
            _config = config;
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _audioSourceHost = audioSourceHost ?? throw new ArgumentNullException(nameof(audioSourceHost));
        }

        /// <summary>
        ///     指定グループのAudioSourceを取得する。
        /// </summary>
        /// <param name="groupName"> Configに登録されたオーディオグループ名。 </param>
        /// <returns> 対応するAudioSource。未登録の場合はnull。 </returns>
        internal AudioSource GetAudioSource(string groupName)
        {
            // AudioSourceはAudioMixerの構成が必要になった最初のアクセスまで生成しない。
            EnsureGroupsBuilt();

            return _registry.TryGet(groupName, out GroupEntity entity)
                ? entity.Source
                : null;
        }

        /// <summary>
        ///     指定グループの音量を割合で変更する。
        /// </summary>
        /// <param name="groupName"> Configに登録されたオーディオグループ名。 </param>
        /// <param name="ratio"> 0から1までの音量割合。 </param>
        internal void SetVolumeRatio(string groupName, float ratio)
        {
            // 音量変更だけが先に呼ばれても対象グループを解決できるよう遅延構築する。
            EnsureGroupsBuilt();

            // Configに存在しないグループは反映先が無いため何も変更しない。
            if (!_registry.TryGet(groupName, out GroupEntity entity)) { return; }

            // 公開パラメーターが無いグループはdB値へ変換できないため、診断して終了する。
            if (!entity.TryGetVolumeDecibel(ratio, out float decibel))
            {
                Logger.LogDirectForDebug($"{groupName}のボリュームがありません", LogKindEnum.Warning);
                return;
            }

            // SetFloatのキーにはMixerで公開したパラメーター名を、値には0-1ではなくdBを渡す。
            _config?.AudioMixer.SetFloat(entity.ExposedVolumeParameterName, decibel);
        }

        /// <summary>
        ///     生成済みAudioSourceと登録を解放する。
        /// </summary>
        internal void Reset()
        {
            // AudioSourceを所有するGameObjectを破棄してから、対応するグループ登録を消去する。
            _audioSourceHost.Release();
            _registry.Clear();
        }

        #endregion

        #region 内部処理

        private readonly AudioConfig _config;
        private readonly GroupRegistry _registry;
        private readonly ISourceHost _audioSourceHost;

        /// <summary>
        ///     Configに定義されたAudioMixerグループを構築する。
        /// </summary>
        /// <remarks> AudioMixerが未割り当ての場合も、警告を繰り返さないため構築済みとして記録する。 </remarks>
        private void EnsureGroupsBuilt()
        {
            // 生成済みAudioSourceを重複させないため、構築はServiceの状態につき一度だけ行う。
            if (_registry.IsBuilt) { return; }

            // Mixer未割り当てでも次回呼び出しで同じ警告を繰り返さないよう先に記録する。
            _registry.MarkBuilt();

            AudioMixer mixer = _config?.AudioMixer;

            // ConfigまたはAudioMixerが無い場合はAudioSourceの所有オブジェクトも生成しない。
            if (!mixer)
            {
                Logger.LogDirectForDebug("オーディオミキサーがアサインされていません", LogKindEnum.Warning);
                return;
            }

            Logger.AddTextForDebug("Sonorityを初期化しました。");

            // Configで名前を指定された各グループをAudioMixerの構成へ結び付ける。
            foreach (AudioConfig.AudioGroupConfig settings in GetGroupSettings()) { BuildGroup(mixer, settings); }

            Logger.LogTextForDebug();
        }

        /// <summary>
        ///     Configから有効なグループ設定を列挙する。
        /// </summary>
        /// <returns> グループ名が設定されている設定の一覧。 </returns>
        private IEnumerable<AudioConfig.AudioGroupConfig> GetGroupSettings()
        {
            return _config.AudioGroupSettingList
                .Where(settings => settings != null
                    && !string.IsNullOrEmpty(settings.AudioGroupName));
        }

        /// <summary>
        ///     1グループ分のAudioSourceを生成してレジストリへ登録する。
        /// </summary>
        /// <param name="mixer"> 対象のAudioMixer。 </param>
        /// <param name="settings"> グループの再生設定。 </param>
        private void BuildGroup(AudioMixer mixer, AudioConfig.AudioGroupConfig settings)
        {
            string groupName = settings.AudioGroupName;

            // Configの名前と一致するAudioMixerGroupが無ければ、誤った出力先を持つSourceを作らない。
            AudioMixerGroup group = mixer.FindMatchingGroups(groupName).FirstOrDefault();
            if (!group)
            {
                Logger.AddTextForDebug($"{groupName} is not a valid AudioMixerGroup.");
                return;
            }

            // グループごとに専用のAudioSourceを生成し、Mixerの出力先と再生設定を反映する。
            AudioSource source = _audioSourceHost.CreateAudioSource();
            source.outputAudioMixerGroup = group;
            source.playOnAwake = false;
            if (settings.IsLoop) { source.loop = true; }

            // 初期音量が取得できない場合はnullのまま保持する。
            // 旧実装は `volume ?? 0` としており、そのせいで「ボリュームがありません」の
            // 分岐が到達不能になっていた。
            float? volume = ResolveOriginalVolume(mixer, settings, groupName);

            // 音量の公開パラメーター名と初期dB値を、割合指定の変換規則と一緒に保持する。
            _registry.TryAdd(new GroupEntity(
                groupName,
                group,
                source,
                settings.ExposedVolumeParameterName,
                volume));
        }

        /// <summary>
        ///     公開パラメーターから初期音量を取得する。
        /// </summary>
        /// <param name="mixer"> 対象のAudioMixer。 </param>
        /// <param name="settings"> グループの再生設定。 </param>
        /// <param name="groupName"> ログへ出すグループ名。 </param>
        /// <returns> 取得できた初期音量。取得できない場合はnull。 </returns>
        private static float? ResolveOriginalVolume(
            AudioMixer mixer,
            AudioConfig.AudioGroupConfig settings,
            string groupName)
        {
            // GetFloatにはAudioMixerGroup名ではなく、Mixerで公開したパラメーター名を渡す。
            if (!string.IsNullOrEmpty(settings.ExposedVolumeParameterName)
                && mixer.GetFloat(settings.ExposedVolumeParameterName, out float value))
            {
                Logger.AddTextForDebug($"{groupName}は正常に追加されました。volume : {value}");
                return value;
            }

            Logger.AddTextForDebug($"{groupName}のVolumeParameterが見つかりませんでした");
            return null;
        }

        #endregion
    }
}
