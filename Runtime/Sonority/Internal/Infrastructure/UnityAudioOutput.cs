using System;
using System.Collections.Generic;

using SymphonyFramework.Config;
using SymphonyFramework.Debugger;

using UnityEngine;
using UnityEngine.Audio;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.SonorityModule
{
    /// <summary>
    ///     UnityのAudioSourceとAudioMixerで音を鳴らす標準の出力先。
    /// </summary>
    /// <remarks>
    ///     音量の変換規則は<see cref="GroupEntity"/>、所有オブジェクトは<see cref="ISourceHost"/>へ委譲する。
    /// </remarks>
    internal sealed class UnityAudioOutput : IAudioOutputPort, ISourceProvider
    {
        #region 外部向けAPI

        /// <summary>
        ///     Config、グループの保持先、AudioSourceの生成先を指定して生成する。
        /// </summary>
        /// <param name="config"> オーディオミキサーとグループ設定。 </param>
        /// <param name="registry"> グループを所有するレジストリ。 </param>
        /// <param name="sourceHost"> AudioSourceの生成と解放を担う所有者。 </param>
        internal UnityAudioOutput(AudioConfig config, GroupRegistry registry, ISourceHost sourceHost)
        {
            // Configは未割り当て状態の診断に使うため許容し、必須の協調先だけを生成時に検証する。
            _config = config;
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _sourceHost = sourceHost ?? throw new ArgumentNullException(nameof(sourceHost));
        }

        /// <summary>
        ///     キーに対応するAudioClipを、指定グループで鳴らす。
        /// </summary>
        /// <param name="handle"> この再生を表すハンドル。 </param>
        /// <param name="request"> 再生の指定。 </param>
        /// <returns> 再生を始めた場合はtrue。 </returns>
        public bool TryPlay(SoundHandle handle, SoundRequest request)
        {
            EnsureGroupsBuilt();

            // グループとキーのどちらが足りないか分かるよう、別々に診断する。
            if (!_channels.TryGetValue(request.GroupName, out Channel channel))
            {
                Logger.LogDirectForDebug(
                    $"[{nameof(Sonority)}] グループ {request.GroupName} はConfigに登録されていません。",
                    LogKindEnum.Warning);
                return false;
            }

            // シーン遷移などで破棄されたAudioClipも、未登録と同じく鳴らせない。
            if (!_clips.TryGetValue(request.Key, out AudioClip clip) || !clip)
            {
                Logger.LogDirectForDebug(
                    $"[{nameof(Sonority)}] キー {request.Key} のAudioClipが登録されていません。",
                    LogKindEnum.Warning);
                return false;
            }

            if (!channel.Voices.TryRent(handle, out AudioSource source))
            {
                Logger.LogDirectForDebug(
                    $"[{nameof(Sonority)}] グループ {request.GroupName} は繰り返し再生だけで上限に達しています。",
                    LogKindEnum.Warning);
                return false;
            }

            // 使い回したAudioSourceに前の再生の指定を残さないよう、全ての項目を設定する。
            source.clip = clip;
            source.volume = request.Volume;
            source.pitch = request.Pitch;
            source.loop = channel.IsLoop || request.IsLoop;
            source.Play();
            return true;
        }

        /// <summary>
        ///     再生を止める。
        /// </summary>
        /// <param name="handle"> 止める再生。 </param>
        public void Stop(SoundHandle handle)
        {
            // 鳴り終わった音や、別の音に使われたAudioSourceは止めない。
            if (TryGetPlaying(handle, out AudioSource source)) { source.Stop(); }
        }

        /// <summary>
        ///     再生中か確認する。
        /// </summary>
        /// <param name="handle"> 確認する再生。 </param>
        /// <returns> 再生中の場合はtrue。 </returns>
        public bool IsPlaying(SoundHandle handle) => TryGetPlaying(handle, out _);

        /// <summary>
        ///     指定グループの音量をAudioMixerへ反映する。
        /// </summary>
        /// <param name="groupName"> Configに登録されたオーディオグループ名。 </param>
        /// <param name="ratio"> 0から1までの音量割合。 </param>
        public void SetVolume(string groupName, float ratio)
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
            _config.AudioMixer.SetFloat(entity.ExposedVolumeParameterName, decibel);
        }

        /// <summary>
        ///     指定グループのAudioSourceを取得する。
        /// </summary>
        /// <param name="groupName"> Configに登録されたオーディオグループ名。 </param>
        /// <returns> 対応するAudioSource。未登録の場合はnull。 </returns>
        public AudioSource GetSource(string groupName)
        {
            // AudioSourceはAudioMixerの構成が必要になった最初のアクセスまで生成しない。
            EnsureGroupsBuilt();
            return _channels.TryGetValue(groupName, out Channel channel) ? channel.Source : null;
        }

        /// <summary>
        ///     キーに対応するAudioClipを登録する。
        /// </summary>
        /// <param name="key"> 音を表すキー。登録済みの場合は置き換える。 </param>
        /// <param name="clip"> 鳴らすAudioClip。 </param>
        public void RegisterClip(string key, AudioClip clip) => _clips[key] = clip;

        /// <summary>
        ///     キーに対応するAudioClipの登録を解除する。
        /// </summary>
        /// <param name="key"> 音を表すキー。 </param>
        /// <returns> 登録を解除した場合はtrue。 </returns>
        public bool UnregisterClip(string key) => _clips.Remove(key);

        /// <summary>
        ///     生成済みAudioSourceと全ての登録を解放する。
        /// </summary>
        public void Release()
        {
            // AudioSourceを所有するGameObjectを破棄してから、対応する登録を消去する。
            _sourceHost.Release();
            _registry.Clear();
            _channels.Clear();
            _clips.Clear();
        }

        #endregion

        #region 内部処理

        private readonly AudioConfig _config;
        private readonly GroupRegistry _registry;
        private readonly ISourceHost _sourceHost;
        private readonly Dictionary<string, Channel> _channels = new();
        private readonly Dictionary<string, AudioClip> _clips = new();

        /// <summary>
        ///     再生中のAudioSourceを、全てのグループから検索する。
        /// </summary>
        /// <param name="handle"> 検索する再生。 </param>
        /// <param name="source"> 再生中のAudioSource。見つからない場合はnull。 </param>
        /// <returns> 再生中の場合はtrue。 </returns>
        private bool TryGetPlaying(SoundHandle handle, out AudioSource source)
        {
            // グループ数と上限が小さいため、再生ごとの記録を持たずに検索する。
            foreach (Channel channel in _channels.Values)
            {
                if (channel.Voices.TryGetPlaying(handle, out source)) { return true; }
            }

            source = null;
            return false;
        }

        /// <summary>
        ///     Configに定義されたAudioMixerグループを構築する。
        /// </summary>
        /// <remarks> AudioMixerが未割り当ての場合も、警告を繰り返さないため構築済みとして記録する。 </remarks>
        private void EnsureGroupsBuilt()
        {
            // 生成済みAudioSourceを重複させないため、構築は解放されるまで一度だけ行う。
            if (_registry.IsBuilt) { return; }

            // Mixer未割り当てでも次回呼び出しで同じ警告を繰り返さないよう先に記録する。
            _registry.MarkBuilt();

            AudioMixer mixer = _config ? _config.AudioMixer : null;

            // ConfigまたはAudioMixerが無い場合はAudioSourceの所有オブジェクトも生成しない。
            if (!mixer)
            {
                Logger.LogDirectForDebug("オーディオミキサーがアサインされていません", LogKindEnum.Warning);
                return;
            }

            Logger.AddTextForDebug("Sonorityを初期化しました。");

            // Configで名前を指定された各グループをAudioMixerの構成へ結び付ける。
            foreach (AudioConfig.AudioGroupConfig settings in _config.AudioGroupSettingList)
            {
                if (settings == null || string.IsNullOrEmpty(settings.AudioGroupName)) { continue; }

                BuildGroup(mixer, settings);
            }

            Logger.LogTextForDebug();
        }

        /// <summary>
        ///     1グループ分のAudioSourceを生成して登録する。
        /// </summary>
        /// <param name="mixer"> 対象のAudioMixer。 </param>
        /// <param name="settings"> グループの再生設定。 </param>
        private void BuildGroup(AudioMixer mixer, AudioConfig.AudioGroupConfig settings)
        {
            string groupName = settings.AudioGroupName;

            // 重複した設定で使われないAudioSourceを作らないよう、生成より先に登録を確認する。
            if (_registry.TryGet(groupName, out _))
            {
                Logger.LogDirect(
                    $"[{nameof(Sonority)}] グループ {groupName} がConfigに重複しています。最初の設定を使います。",
                    LogKindEnum.Warning);
                return;
            }

            // Configの名前と一致するAudioMixerGroupが無ければ、誤った出力先を持つSourceを作らない。
            AudioMixerGroup[] matches = mixer.FindMatchingGroups(groupName);
            if (matches.Length <= 0)
            {
                Logger.AddTextForDebug($"{groupName} is not a valid AudioMixerGroup.");
                return;
            }

            // 初期音量が取得できない場合はnullのまま保持し、音量変更時に診断できるようにする。
            GroupEntity entity = new(
                groupName,
                settings.ExposedVolumeParameterName,
                ResolveOriginalVolume(mixer, settings, groupName));

            // 登録できなかったグループでは、AudioSourceも作らない。
            if (!_registry.TryAdd(entity)) { return; }

            _channels.Add(groupName, new Channel(_sourceHost, matches[0], settings.IsLoop));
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

        /// <summary>
        ///     1グループのUnityオブジェクトをまとめる。
        /// </summary>
        private sealed class Channel
        {
            #region 外部向けAPI

            /// <summary>
            ///     出力先とループの既定値を指定し、利用側へ渡すAudioSourceを生成する。
            /// </summary>
            /// <param name="sourceHost"> AudioSourceの生成先。 </param>
            /// <param name="group"> 出力先のAudioMixerGroup。 </param>
            /// <param name="isLoop"> グループの音を繰り返す場合はtrue。 </param>
            internal Channel(ISourceHost sourceHost, AudioMixerGroup group, bool isLoop)
            {
                _sourceHost = sourceHost;
                _group = group;
                IsLoop = isLoop;

                // 利用側が操作するAudioSourceは、キーによる再生で使い回さない。
                Source = CreateSource();
                Voices = new VoicePool(CreateSource);
            }

            /// <summary> グループの音を繰り返すかどうか。 </summary>
            internal bool IsLoop { get; }

            /// <summary> 利用側へ渡すAudioSource。 </summary>
            internal AudioSource Source { get; }

            /// <summary> キーによる再生に使うAudioSource。 </summary>
            internal VoicePool Voices { get; }

            #endregion

            #region 内部処理

            private readonly ISourceHost _sourceHost;
            private readonly AudioMixerGroup _group;

            /// <summary>
            ///     グループの出力先とループを設定したAudioSourceを生成する。
            /// </summary>
            /// <returns> 生成したAudioSource。 </returns>
            private AudioSource CreateSource()
            {
                AudioSource source = _sourceHost.CreateAudioSource();
                source.outputAudioMixerGroup = _group;
                source.playOnAwake = false;
                source.loop = IsLoop;
                return source;
            }

            #endregion
        }

        #endregion
    }
}
