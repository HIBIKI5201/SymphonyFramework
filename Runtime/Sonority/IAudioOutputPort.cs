namespace SymphonyFramework.SonorityModule
{
    /// <summary>
    ///     音を実際に鳴らす仕組みを差し替えるための契約。
    /// </summary>
    /// <remarks>
    ///     標準ではUnityのAudioSourceで鳴らす。CRIWAREなどを使う場合に実装し、<see cref="Sonority.SetOutput"/>へ渡す。
    ///     全てのメンバーはメインスレッドから呼ばれる。
    /// </remarks>
    public interface IAudioOutputPort
    {
        #region 外部向けAPI

        /// <summary>
        ///     音の再生を始める。
        /// </summary>
        /// <param name="handle"> この再生を表すハンドル。以後の停止と問い合わせで同じ値が渡される。 </param>
        /// <param name="request"> 再生の指定。 </param>
        /// <returns> 再生を始めた場合はtrue。グループかキーを解決できない場合はfalse。 </returns>
        bool TryPlay(SoundHandle handle, SoundRequest request);

        /// <summary>
        ///     再生を止める。
        /// </summary>
        /// <param name="handle"> 止める再生。終わった再生のハンドルが渡された場合は何もしない。 </param>
        void Stop(SoundHandle handle);

        /// <summary>
        ///     再生中か確認する。
        /// </summary>
        /// <param name="handle"> 確認する再生。 </param>
        /// <returns> 再生中の場合はtrue。 </returns>
        bool IsPlaying(SoundHandle handle);

        /// <summary>
        ///     グループの音量を変更する。
        /// </summary>
        /// <param name="groupName"> オーディオグループ名。未登録の場合は何もしない。 </param>
        /// <param name="ratio"> 0から1までの音量割合。 </param>
        void SetVolume(string groupName, float ratio);

        /// <summary>
        ///     全ての再生を止め、所有する資源を解放する。
        /// </summary>
        /// <remarks> Sonorityの終了時と、別の出力へ差し替えたときに呼ばれる。 </remarks>
        void Release();

        #endregion
    }
}
