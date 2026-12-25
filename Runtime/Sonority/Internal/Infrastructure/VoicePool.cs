using System;
using System.Collections.Generic;

using UnityEngine;

namespace SymphonyFramework.SonorityModule
{
    /// <summary>
    ///     1グループの中で同時に鳴らす音へ、AudioSourceを使い回す。
    /// </summary>
    internal sealed class VoicePool
    {
        #region 外部向けAPI

        /// <summary> 1グループで同時に鳴らせる音の数。 </summary>
        internal const int MAX_VOICE_COUNT = 16;

        /// <summary>
        ///     グループへ出力するAudioSourceの生成方法を指定して生成する。
        /// </summary>
        /// <param name="createSource"> グループの出力先を設定したAudioSourceを作る処理。 </param>
        internal VoicePool(Func<AudioSource> createSource)
        {
            _createSource = createSource ?? throw new ArgumentNullException(nameof(createSource));
        }

        /// <summary>
        ///     音を鳴らすAudioSourceを確保する。
        /// </summary>
        /// <remarks> 上限まで鳴っている場合は、繰り返しではない最も古い音を止めて使う。 </remarks>
        /// <param name="handle"> 確保する再生。 </param>
        /// <param name="source"> 確保したAudioSource。確保できない場合はnull。 </param>
        /// <returns> 確保できた場合はtrue。全ての音が繰り返し再生中の場合はfalse。 </returns>
        internal bool TryRent(SoundHandle handle, out AudioSource source)
        {
            Voice oldest = null;
            foreach (Voice voice in _voices)
            {
                // 鳴り終わったAudioSourceがあれば、新しく作らずに使う。
                if (!voice.Source.isPlaying)
                {
                    voice.Handle = handle;
                    source = voice.Source;
                    return true;
                }

                // 番号は再生順に増えるため、最小の番号が最も古い再生を表す。
                if (!voice.Source.loop && (oldest == null || voice.Handle.Id < oldest.Handle.Id)) { oldest = voice; }
            }

            // 上限までは、同時に鳴る音の数に合わせてAudioSourceを増やす。
            if (_voices.Count < MAX_VOICE_COUNT)
            {
                source = _createSource();
                _voices.Add(new Voice(source) { Handle = handle });
                return true;
            }

            // BGMなどの繰り返し再生だけで埋まっている場合は、それを止めてまで鳴らさない。
            if (oldest == null)
            {
                source = null;
                return false;
            }

            oldest.Source.Stop();
            oldest.Handle = handle;
            source = oldest.Source;
            return true;
        }

        /// <summary>
        ///     再生中のAudioSourceを検索する。
        /// </summary>
        /// <param name="handle"> 検索する再生。 </param>
        /// <param name="source"> 再生中のAudioSource。見つからない場合はnull。 </param>
        /// <returns> 再生中の場合はtrue。 </returns>
        internal bool TryGetPlaying(SoundHandle handle, out AudioSource source)
        {
            foreach (Voice voice in _voices)
            {
                // 使い回された後の古いハンドルは、番号が一致しないため見つからない。
                if (voice.Handle == handle && voice.Source.isPlaying)
                {
                    source = voice.Source;
                    return true;
                }
            }

            source = null;
            return false;
        }

        #endregion

        #region 内部処理

        private readonly Func<AudioSource> _createSource;
        private readonly List<Voice> _voices = new();

        /// <summary>
        ///     AudioSourceと、現在の再生を対にする。
        /// </summary>
        private sealed class Voice
        {
            #region 外部向けAPI

            /// <summary>
            ///     使い回すAudioSourceを指定して生成する。
            /// </summary>
            /// <param name="source"> 使い回すAudioSource。 </param>
            internal Voice(AudioSource source)
            {
                Source = source;
            }

            /// <summary> 使い回すAudioSource。 </summary>
            internal AudioSource Source { get; }

            /// <summary> 最後に鳴らした再生。 </summary>
            internal SoundHandle Handle { get; set; }

            #endregion
        }

        #endregion
    }
}
