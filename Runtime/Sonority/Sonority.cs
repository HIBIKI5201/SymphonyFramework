using System;

using SymphonyFramework.Core;
using SymphonyFramework.Exceptions;

using UnityEngine;


using SymphonyFramework.Config;

namespace SymphonyFramework.SonorityModule
{
    /// <summary>
    ///     オーディオ再生APIを提供する。
    /// </summary>
    /// <remarks> 引数を検証して<see cref="SonorityService"/>へ処理を委譲する。 </remarks>
    public static class Sonority
    {
        #region 外部向けAPI

        /// <summary>
        ///     指定したミキサーグループの音量を割合で変更する。
        /// </summary>
        /// <param name="name"> Configに登録されたオーディオグループ名。 </param>
        /// <param name="value"> 0から1までの音量割合。 </param>
        /// <exception cref="ArgumentException"> nameがnullまたは空の場合。 </exception>
        /// <exception cref="ArgumentOutOfRangeException"> valueが0から1の範囲外の場合。 </exception>
        /// <exception cref="NotInitializedException"> Sonorityが未初期化の場合。 </exception>
        /// <remarks> Configに無いグループ名は、反映先が無いため何も変更しない。 </remarks>
        public static void SetVolume(string name, float value)
        {
            SonorityService service = EnsureInitialized();
            ValidateName(name);

            // 音量へ変換できる0から1の割合だけを受け付ける。比較が常にfalseになるNaNも拒否する。
            if (!(value >= 0 && value <= 1))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    value,
                    "音量割合は0から1の範囲で指定してください。");
            }

            service.SetVolumeRatio(name, value);
        }

        /// <summary>
        ///     指定したグループのAudioSourceを取得する。
        /// </summary>
        /// <param name="name"> Configに登録されたオーディオグループ名。 </param>
        /// <returns> 対応するAudioSource。 </returns>
        /// <exception cref="ArgumentException"> nameがnullまたは空、またはConfigに無いグループ名の場合。 </exception>
        /// <exception cref="NotInitializedException"> Sonorityが未初期化の場合。 </exception>
        /// <exception cref="NotSupportedException"> <see cref="SetOutput"/>で出力先を差し替えている場合。 </exception>
        /// <remarks> グループが無いかもしれない場合は <see cref="TryGetSource" /> を使う。 </remarks>
        public static AudioSource GetSource(string name)
        {
            SonorityService service = EnsureInitialized();
            ValidateName(name);

            // 必須取得のため、未登録をnullで返さず呼び出し側へ設定漏れとして知らせる。
            AudioSource source = GetSourceProvider(service).GetSource(name);
            if (source == null)
            {
                throw new ArgumentException(
                    $"オーディオグループ {name} はConfigに登録されていません。",
                    nameof(name));
            }

            return source;
        }

        /// <summary>
        ///     指定したグループのAudioSourceの取得を試みる。
        /// </summary>
        /// <param name="name"> Configに登録されたオーディオグループ名。 </param>
        /// <param name="source"> 取得できたAudioSource。取得できない場合はnull。 </param>
        /// <returns> 取得できた場合はtrue。nameがnullまたは空、Configに無いグループ名、出力先を差し替えている場合はfalse。 </returns>
        /// <exception cref="NotInitializedException"> Sonorityが未初期化の場合。 </exception>
        public static bool TryGetSource(string name, out AudioSource source)
        {
            SonorityService service = EnsureInitialized();

            // 入力欄の途中の値などを渡しても落ちないよう、取得できない名前はfalseで返す。
            source = !string.IsNullOrEmpty(name) && service.Output is ISourceProvider provider
                ? provider.GetSource(name)
                : null;
            return source != null;
        }

        /// <summary>
        ///     キーで指定した音を鳴らす。
        /// </summary>
        /// <param name="groupName"> 出力先のオーディオグループ名。 </param>
        /// <param name="key"> 音を表すキー。標準の出力先では<see cref="RegisterClip"/>で登録したもの。 </param>
        /// <returns> 始めた再生を表すハンドル。 </returns>
        /// <exception cref="ArgumentException"> 名前がnullまたは空、またはグループかキーを解決できない場合。 </exception>
        /// <exception cref="NotInitializedException"> Sonorityが未初期化の場合。 </exception>
        /// <remarks> 音量などを指定する場合や、鳴らせないことがある場合は<see cref="TryPlay"/>を使う。 </remarks>
        public static SoundHandle Play(string groupName, string key)
        {
            // 必ず鳴る前提の呼び出しなので、鳴らせない場合は設定漏れとして知らせる。
            if (TryPlay(new SoundRequest(groupName, key), out SoundHandle handle)) { return handle; }

            throw new ArgumentException($"グループ {groupName} でキー {key} の音を鳴らせません。登録を確認してください。");
        }

        /// <summary>
        ///     指定した音を鳴らすことを試みる。
        /// </summary>
        /// <param name="request"> 再生の指定。 </param>
        /// <param name="handle"> 始めた再生を表すハンドル。始められなかった場合は無効なハンドル。 </param>
        /// <returns> 再生を始めた場合はtrue。 </returns>
        /// <exception cref="ArgumentException"> グループ名とキーを持たない指定の場合。 </exception>
        /// <exception cref="NotInitializedException"> Sonorityが未初期化の場合。 </exception>
        public static bool TryPlay(SoundRequest request, out SoundHandle handle) =>
            EnsureInitialized().TryPlay(request, out handle);

        /// <summary>
        ///     再生を止める。
        /// </summary>
        /// <param name="handle"> 止める再生。無効か、終わった再生の場合は何もしない。 </param>
        /// <exception cref="NotInitializedException"> Sonorityが未初期化の場合。 </exception>
        public static void Stop(SoundHandle handle) => EnsureInitialized().Stop(handle);

        /// <summary>
        ///     再生中か確認する。
        /// </summary>
        /// <param name="handle"> 確認する再生。 </param>
        /// <returns> 再生中の場合はtrue。 </returns>
        /// <exception cref="NotInitializedException"> Sonorityが未初期化の場合。 </exception>
        public static bool IsPlaying(SoundHandle handle) => EnsureInitialized().IsPlaying(handle);

        /// <summary>
        ///     標準の出力先で、キーに対応するAudioClipを登録する。
        /// </summary>
        /// <param name="key"> 音を表すキー。登録済みの場合は置き換える。 </param>
        /// <param name="clip"> 鳴らすAudioClip。 </param>
        /// <exception cref="ArgumentException"> キーがnullまたは空の場合。 </exception>
        /// <exception cref="ArgumentNullException"> clipがnullの場合。 </exception>
        /// <exception cref="NotInitializedException"> Sonorityが未初期化の場合。 </exception>
        /// <exception cref="NotSupportedException"> <see cref="SetOutput"/>で出力先を差し替えている場合。 </exception>
        public static void RegisterClip(string key, AudioClip clip)
        {
            SonorityService service = EnsureInitialized();
            if (string.IsNullOrEmpty(key)) { throw new ArgumentException("音のキーを指定してください。", nameof(key)); }

            if (!clip) { throw new ArgumentNullException(nameof(clip)); }

            GetSourceProvider(service).RegisterClip(key, clip);
        }

        /// <summary>
        ///     標準の出力先で、キーに対応するAudioClipの登録を解除する。
        /// </summary>
        /// <param name="key"> 音を表すキー。 </param>
        /// <returns> 登録を解除した場合はtrue。再生中の音は止めない。 </returns>
        /// <exception cref="ArgumentException"> キーがnullまたは空の場合。 </exception>
        /// <exception cref="NotInitializedException"> Sonorityが未初期化の場合。 </exception>
        /// <exception cref="NotSupportedException"> <see cref="SetOutput"/>で出力先を差し替えている場合。 </exception>
        public static bool UnregisterClip(string key)
        {
            SonorityService service = EnsureInitialized();
            if (string.IsNullOrEmpty(key)) { throw new ArgumentException("音のキーを指定してください。", nameof(key)); }

            return GetSourceProvider(service).UnregisterClip(key);
        }

        /// <summary>
        ///     音を鳴らす仕組みを差し替える。
        /// </summary>
        /// <param name="output"> 新しい出力先。Sonorityの終了時に解放される。 </param>
        /// <exception cref="ArgumentNullException"> outputがnullの場合。 </exception>
        /// <exception cref="NotInitializedException"> Sonorityが未初期化の場合。 </exception>
        /// <remarks>
        ///     前の出力先は解放され、再生中の音は止まる。Play Modeへ入るたびに標準の出力先へ戻る。
        /// </remarks>
        public static void SetOutput(IAudioOutputPort output) => EnsureInitialized().ReplaceOutput(output);

        #endregion

        #region 内部処理

        private static SonorityService _service;

        /// <summary>
        ///     Compositionから内部レイヤーが結合済みであることを確認する。
        /// </summary>
        /// <returns> 処理を委譲するService。 </returns>
        private static SonorityService EnsureInitialized()
        {
            return _service ?? throw new NotInitializedException(typeof(Sonority));
        }

        /// <summary>
        ///     UnityのAudioSourceとAudioClipを扱える出力先を取得する。
        /// </summary>
        /// <param name="service"> 出力先を持つService。 </param>
        /// <returns> 標準の出力先。 </returns>
        /// <exception cref="NotSupportedException"> 出力先を差し替えている場合。 </exception>
        private static ISourceProvider GetSourceProvider(SonorityService service)
        {
            // 差し替えた出力先がAudioSourceを使うとは限らないため、設定漏れと区別して知らせる。
            return service.Output as ISourceProvider
                ?? throw new NotSupportedException(
                    $"[{nameof(Sonority)}] 差し替えた出力先では、AudioSourceとAudioClipを直接扱うAPIを使えません。");
        }

        /// <summary>
        ///     Configの検索に使える名前か検証する。
        /// </summary>
        /// <param name="name"> 検証するオーディオグループ名。 </param>
        /// <exception cref="ArgumentException"> nameがnullまたは空の場合。 </exception>
        private static void ValidateName(string name)
        {
            // Configの検索に使えない名前は、未登録グループと区別するため呼び出し誤りとして扱う。
            if (string.IsNullOrEmpty(name)) { throw new ArgumentException("オーディオグループ名を指定してください。", nameof(name)); }
        }

        /// <summary> Sonorityが初期化済みかどうか。 </summary>
        internal static bool IsInitialized => _service != null;

        /// <summary>
        ///     Configを受け取り、内部レイヤーを結合する。
        /// </summary>
        /// <param name="config"> オーディオミキサーとグループ設定。 </param>
        /// <param name="systemObjectFactory"> AudioSource所有用GameObjectの生成契約。 </param>
        internal static void Initialize(
            AudioConfig config,
            ISystemObjectFactory systemObjectFactory)
        {
            // Domain Reloadなしで再初期化されても、前回のAudioSourceと参照を残さない。
            ResetRuntimeState();

            // AudioMixer設定、グループ状態、Unityオブジェクトの寿命を各内部層へ分離して結合する。
            _service = new SonorityService(new UnityAudioOutput(
                config,
                new GroupRegistry(),
                new SourceHost(systemObjectFactory)));
        }

        /// <summary>
        ///     生成済みAudioSourceとランタイム状態を解放する。
        /// </summary>
        internal static void ResetRuntimeState()
        {
            // 生成済みのUnityオブジェクトを先に解放してから、Compositionの参照を破棄する。
            _service?.Reset();
            _service = null;
        }

        #endregion
    }
}
