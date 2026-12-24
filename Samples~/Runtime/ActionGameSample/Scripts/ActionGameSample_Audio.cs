using SymphonyFramework.SonorityModule;

using UnityEngine;

namespace SymphonyFramework.Samples.ActionGameSample
{
    /// <summary> BGMと効果音の再生と音量。 </summary>
    /// <remarks>
    ///     AudioMixerに「BGM」「SE」のグループがあればSonorityで鳴らす。
    ///     無いプロジェクトでも試せるよう、その場合は自前のAudioSourceで鳴らす。
    /// </remarks>
    public sealed class ActionGameSample_Audio
    {
        private const string BGM_GROUP = "BGM";
        private const string SE_GROUP = "SE";

        private readonly ActionGameSample_SaveData _save;
        private readonly AudioSource _bgm;
        private readonly AudioSource _se;
        private readonly bool _usesBgmGroup;
        private readonly bool _usesSeGroup;

        /// <summary> 再生先を決め、保存されている音量を反映する。 </summary>
        /// <param name="save"> 音量を持つセーブデータ。 </param>
        /// <param name="fallback"> グループが無いときに使うAudioSourceを足す先。 </param>
        public ActionGameSample_Audio(ActionGameSample_SaveData save, GameObject fallback)
        {
            _save = save;
            _usesBgmGroup = Sonority.TryGetSource(BGM_GROUP, out _bgm);
            _usesSeGroup = Sonority.TryGetSource(SE_GROUP, out _se);

            if (!_usesBgmGroup) { _bgm = fallback.AddComponent<AudioSource>(); }

            if (!_usesSeGroup) { _se = fallback.AddComponent<AudioSource>(); }

            BgmVolume = save.BgmVolume;
            SeVolume = save.SeVolume;
        }

        /// <summary> BGMの音量（0から1）。 </summary>
        public float BgmVolume
        {
            get => _save.BgmVolume;
            set
            {
                _save.BgmVolume = Mathf.Clamp01(value);
                Apply(_bgm, _usesBgmGroup, BGM_GROUP, _save.BgmVolume);
            }
        }

        /// <summary> 効果音の音量（0から1）。 </summary>
        public float SeVolume
        {
            get => _save.SeVolume;
            set
            {
                _save.SeVolume = Mathf.Clamp01(value);
                Apply(_se, _usesSeGroup, SE_GROUP, _save.SeVolume);
            }
        }

        /// <summary> BGMを繰り返し流す。 </summary>
        /// <param name="clip"> 流す曲。 </param>
        public void PlayBgm(AudioClip clip)
        {
            _bgm.clip = clip;
            _bgm.loop = true;
            _bgm.Play();
        }

        /// <summary> BGMを止める。SonorityのAudioSourceはシーンをまたいで残るため、終了時に必ず呼ぶ。 </summary>
        public void StopBgm()
        {
            if (_bgm == null) { return; }

            _bgm.Stop();
            _bgm.clip = null;
        }

        /// <summary> 効果音を1回鳴らす。 </summary>
        /// <param name="clip"> 鳴らす音。 </param>
        public void PlaySe(AudioClip clip) => _se.PlayOneShot(clip);

        /// <summary> 再生先に合った方法で音量を変える。 </summary>
        /// <param name="source"> 再生先。 </param>
        /// <param name="usesGroup"> Sonorityのグループならtrue。 </param>
        /// <param name="group"> グループ名。 </param>
        /// <param name="volume"> 音量（0から1）。 </param>
        private static void Apply(AudioSource source, bool usesGroup, string group, float volume)
        {
            if (usesGroup) { Sonority.SetVolume(group, volume); }
            else { source.volume = volume; }
        }
    }
}
