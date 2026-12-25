using System;

namespace SymphonyFramework.SonorityModule
{
    /// <summary>
    ///     再生ごとの番号を発行し、音の操作を出力先へ渡す。
    /// </summary>
    /// <remarks> 音を鳴らす仕組みは<see cref="IAudioOutputPort"/>へ委譲し、UnityのオーディオAPIには依存しない。 </remarks>
    internal sealed class SonorityService
    {
        #region 外部向けAPI

        /// <summary>
        ///     音の出力先を指定して生成する。
        /// </summary>
        /// <param name="output"> 音を鳴らす出力先。 </param>
        internal SonorityService(IAudioOutputPort output)
        {
            // 出力先が無ければどの操作も成立しないため、生成時に拒否する。
            Output = output ?? throw new ArgumentNullException(nameof(output));
        }

        /// <summary> 現在の音の出力先。 </summary>
        internal IAudioOutputPort Output { get; private set; }

        /// <summary>
        ///     音の再生を試みる。
        /// </summary>
        /// <param name="request"> 再生の指定。 </param>
        /// <param name="handle"> 始めた再生を表すハンドル。始められなかった場合は無効なハンドル。 </param>
        /// <returns> 再生を始めた場合はtrue。 </returns>
        internal bool TryPlay(SoundRequest request, out SoundHandle handle)
        {
            // コンストラクターを通らないdefaultの指定は、出力先へ渡す前に拒否する。
            if (string.IsNullOrEmpty(request.GroupName) || string.IsNullOrEmpty(request.Key))
            {
                throw new ArgumentException("グループ名とキーを指定してください。", nameof(request));
            }

            // 終わった再生のハンドルが別の音を指さないよう、失敗した番号も再利用しない。
            _lastId++;
            SoundHandle issued = new(_lastId);
            bool isStarted = Output.TryPlay(issued, request);
            handle = isStarted ? issued : default;
            return isStarted;
        }

        /// <summary>
        ///     再生を止める。
        /// </summary>
        /// <param name="handle"> 止める再生。 </param>
        internal void Stop(SoundHandle handle)
        {
            // どの音も指さないハンドルは、出力先へ問い合わせず何もしない。
            if (handle.IsValid) { Output.Stop(handle); }
        }

        /// <summary>
        ///     再生中か確認する。
        /// </summary>
        /// <param name="handle"> 確認する再生。 </param>
        /// <returns> 再生中の場合はtrue。 </returns>
        internal bool IsPlaying(SoundHandle handle) => handle.IsValid && Output.IsPlaying(handle);

        /// <summary>
        ///     グループの音量を割合で変更する。
        /// </summary>
        /// <param name="groupName"> オーディオグループ名。 </param>
        /// <param name="ratio"> 0から1までの音量割合。 </param>
        internal void SetVolumeRatio(string groupName, float ratio) => Output.SetVolume(groupName, ratio);

        /// <summary>
        ///     音の出力先を差し替え、前の出力先を解放する。
        /// </summary>
        /// <param name="output"> 新しい出力先。 </param>
        internal void ReplaceOutput(IAudioOutputPort output)
        {
            if (output == null) { throw new ArgumentNullException(nameof(output)); }

            // 使用中の出力先を渡された場合は、解放して使えなくしないよう何もしない。
            if (ReferenceEquals(Output, output)) { return; }

            // 解放が失敗しても古い出力先へ戻らないよう、先に差し替える。番号は出力先をまたいで続ける。
            IAudioOutputPort previous = Output;
            Output = output;
            previous.Release();
        }

        /// <summary>
        ///     出力先の資源を解放する。
        /// </summary>
        internal void Reset() => Output.Release();

        #endregion

        #region 内部処理

        private long _lastId;

        #endregion
    }
}
