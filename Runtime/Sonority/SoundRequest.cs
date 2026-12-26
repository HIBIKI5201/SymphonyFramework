using System;

namespace SymphonyFramework.SonorityModule
{
    /// <summary>
    ///     1つの音の再生に必要な指定をまとめる。
    /// </summary>
    /// <remarks>
    ///     音は<c>AudioClip</c>ではなくキーで指定するため、音を鳴らす仕組みを差し替えても呼び出し側は変わらない。
    /// </remarks>
    public readonly struct SoundRequest
    {
        #region 外部向けAPI

        /// <summary>
        ///     再生するグループと音を指定して生成する。
        /// </summary>
        /// <param name="groupName"> 出力先のオーディオグループ名。 </param>
        /// <param name="key"> 音を表すキー。 </param>
        /// <param name="volume"> グループの音量に掛ける、0から1までの音量。 </param>
        /// <param name="pitch"> 再生の高さ。1で元の高さ。 </param>
        /// <param name="isLoop"> 止めるまで繰り返す場合はtrue。 </param>
        /// <exception cref="ArgumentException"> グループ名またはキーがnullか空の場合。 </exception>
        /// <exception cref="ArgumentOutOfRangeException"> 音量が0から1の範囲外、または高さが0以下の場合。 </exception>
        public SoundRequest(
            string groupName,
            string key,
            float volume = 1f,
            float pitch = 1f,
            bool isLoop = false)
        {
            // 出力先と音を特定できない指定は、再生側へ渡す前に拒否する。
            if (string.IsNullOrEmpty(groupName))
            {
                throw new ArgumentException("オーディオグループ名を指定してください。", nameof(groupName));
            }

            if (string.IsNullOrEmpty(key)) { throw new ArgumentException("音のキーを指定してください。", nameof(key)); }

            // NaNは大小比較が常にfalseになるため、範囲内であることを条件にして一緒に拒否する。
            if (!(volume >= 0f && volume <= 1f))
            {
                throw new ArgumentOutOfRangeException(nameof(volume), volume, "音量は0から1の範囲で指定してください。");
            }

            if (!(pitch > 0f) || float.IsInfinity(pitch))
            {
                throw new ArgumentOutOfRangeException(nameof(pitch), pitch, "高さは0より大きい値で指定してください。");
            }

            GroupName = groupName;
            Key = key;
            Volume = volume;
            Pitch = pitch;
            IsLoop = isLoop;
        }

        /// <summary> 出力先のオーディオグループ名。 </summary>
        public string GroupName { get; }

        /// <summary> 音を表すキー。 </summary>
        public string Key { get; }

        /// <summary> グループの音量に掛ける、0から1までの音量。 </summary>
        public float Volume { get; }

        /// <summary> 再生の高さ。 </summary>
        public float Pitch { get; }

        /// <summary> 止めるまで繰り返すかどうか。 </summary>
        public bool IsLoop { get; }

        #endregion
    }
}
