using System;

using SymphonyFramework.ManuscriptModule;

namespace SymphonyFramework.Samples.ActionGameSample
{
    /// <summary> 最高記録と音量。Manuscriptで保存する。 </summary>
    [Serializable]
    public sealed class ActionGameSample_SaveData : Content
    {
        /// <summary> 1回の挑戦で集めたコインの最高数。 </summary>
        public int BestCoins;

        /// <summary> 全ステージを終えた最短の秒数。0なら記録が無い。 </summary>
        public float BestSeconds;

        /// <summary> BGMの音量（0から1）。 </summary>
        public float BgmVolume = 0.5f;

        /// <summary> 効果音の音量（0から1）。 </summary>
        public float SeVolume = 0.7f;
    }
}
