using UnityEngine;

namespace SymphonyFramework.SonorityModule
{
    /// <summary>
    ///     UnityのAudioSourceとAudioClipを直接扱える出力先を表す。
    /// </summary>
    /// <remarks> 利用側が差し替えた出力先は実装しないため、AudioSourceを返す公開APIの可否判定に使う。 </remarks>
    internal interface ISourceProvider
    {
        #region 外部向けAPI

        /// <summary>
        ///     指定グループのAudioSourceを取得する。
        /// </summary>
        /// <param name="groupName"> Configに登録されたオーディオグループ名。 </param>
        /// <returns> 対応するAudioSource。未登録の場合はnull。 </returns>
        AudioSource GetSource(string groupName);

        /// <summary>
        ///     キーに対応するAudioClipを登録する。
        /// </summary>
        /// <param name="key"> 音を表すキー。 </param>
        /// <param name="clip"> 鳴らすAudioClip。 </param>
        void RegisterClip(string key, AudioClip clip);

        /// <summary>
        ///     キーに対応するAudioClipの登録を解除する。
        /// </summary>
        /// <param name="key"> 音を表すキー。 </param>
        /// <returns> 登録を解除した場合はtrue。 </returns>
        bool UnregisterClip(string key);

        #endregion
    }
}
