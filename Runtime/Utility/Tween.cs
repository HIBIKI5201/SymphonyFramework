using System;
using System.Threading;
using SymphonyFramework.Debugger;
using SymphonyFramework.FermataModule;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;


using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Utility
{
    /// <summary>
    ///     値をフレーム単位で補間するTweenを提供する。
    /// </summary>
    // 6.x の名前（SymphonyFrameWork.Utility）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Utility",
        sourceAssembly: "SymphonyFrameWork",
        sourceClassName: "SymphonyTween")]
    public static class Tween
    {
        #region 外部向けAPI

        /// <summary>
        ///     指定時間にわたり開始値から終了値まで補間する。
        /// </summary>
        /// <typeparam name="T"> 補間する値の型。 </typeparam>
        /// <param name="s"> 開始値。 </param>
        /// <param name="action"> 補間値を受け取る処理。 </param>
        /// <param name="e"> 終了値。 </param>
        /// <param name="d"> 補間時間。 </param>
        /// <param name="curve"> x軸を正規化して適用するカーブ。 </param>
        /// <param name="token"> Tweenを中断するためのトークン。 </param>
        public static UnityEngine.Awaitable Tweening<T>(T s, Action<T> action, T e, float d,
            AnimationCurve curve = null,
            CancellationToken token = default) where T : struct
        {
            // 止まる条件が無い点だけが違うため、ポーズ対応版と同じ補間処理を使う。
            return PausableTweeningCore(static () => false, s, action, e, d, curve, token);
        }

        /// <summary>
        ///     Pause中の経過を除外し、指定時間にわたり開始値から終了値まで補間する。
        /// </summary>
        /// <typeparam name="T"> 補間する値の型。 </typeparam>
        /// <param name="s"> 開始値。 </param>
        /// <param name="action"> 補間値を受け取る処理。 </param>
        /// <param name="e"> 終了値。 </param>
        /// <param name="d"> 補間時間。 </param>
        /// <param name="curve"> x軸を正規化して適用するカーブ。 </param>
        /// <param name="token"> Tweenを中断するためのトークン。 </param>
        /// <remarks>
        ///     どれか1つでもカテゴリーがポーズ中なら進行を止める。
        ///     止める対象を分けたい場合は
        ///     <see cref="PausableTweening{T, TCategory}" />を使う。
        /// </remarks>
        public static UnityEngine.Awaitable PausableTweening<T>(T s, Action<T> action, T e, float d,
            AnimationCurve curve = null,
            CancellationToken token = default) where T : struct
        {
            return PausableTweeningCore(
                static () => Fermata.IsPausedAny(), s, action, e, d, curve, token);
        }

        /// <summary>
        ///     カテゴリーのPause中の経過を除外し、指定時間にわたり開始値から終了値まで補間する。
        /// </summary>
        /// <typeparam name="T"> 補間する値の型。 </typeparam>
        /// <typeparam name="TCategory"> 進行を止めるカテゴリー。 </typeparam>
        /// <param name="s"> 開始値。 </param>
        /// <param name="action"> 補間値を受け取る処理。 </param>
        /// <param name="e"> 終了値。 </param>
        /// <param name="d"> 補間時間。 </param>
        /// <param name="curve"> x軸を正規化して適用するカーブ。 </param>
        /// <param name="token"> Tweenを中断するためのトークン。 </param>
        /// <returns> 補間処理を表すAwaitable。 </returns>
        /// <remarks>
        ///     **既存のシグネチャは変えていない。** 型引数を増やしたオーバーロードとして足すことで、
        ///     従来の呼び出しをそのまま残している。
        /// </remarks>
        public static UnityEngine.Awaitable PausableTweening<T, TCategory>(T s, Action<T> action, T e, float d,
            AnimationCurve curve = null,
            CancellationToken token = default)
            where T : struct
            where TCategory : IPausable
        {
            return PausableTweeningCore(
                static () => Fermata.IsPaused<TCategory>(), s, action, e, d, curve, token);
        }

        #endregion

        #region 内部処理

        /// <summary>
        ///     ポーズ判定を差し替えられる形で補間の本体を実行する。
        /// </summary>
        /// <typeparam name="T"> 補間する値の型。 </typeparam>
        /// <param name="isPaused"> 現在ポーズ中かを判定する処理。 </param>
        /// <param name="s"> 開始値。 </param>
        /// <param name="action"> 補間値を受け取る処理。 </param>
        /// <param name="e"> 終了値。 </param>
        /// <param name="d"> 補間時間。 </param>
        /// <param name="curve"> x軸を正規化して適用するカーブ。 </param>
        /// <param name="token"> Tweenを中断するためのトークン。 </param>
        /// <returns> 補間処理を表すAwaitable。 </returns>
        /// <remarks>
        ///     **判定だけを差し替える形で、全ての公開メソッドが同じ補間処理を共有する。**
        /// </remarks>
        private static async UnityEngine.Awaitable PausableTweeningCore<T>(
            Func<bool> isPaused, T s, Action<T> action, T e, float d,
            AnimationCurve curve,
            CancellationToken token) where T : struct
        {
            // 補間を定義していない型は、時間を待たずに開発環境のログで知らせる。
            Func<T, T, float, T> interpolate = TweenInterpolator<T>.Interpolate;
            if (interpolate == null)
            {
                Logger.LogDirectForDebug($"{typeof(T).Name}型は{nameof(Tweening)}に対応していません");
                return;
            }

            // 0以下とNaNの時間では経過率を計算できないため、終了値だけを通知して完了する。
            if (!(d > 0f))
            {
                token.ThrowIfCancellationRequested();
                action?.Invoke(e);
                return;
            }

            // カーブの最終キー時刻に依存せず、0から1の経過率で評価できる形へ揃える。
            curve = NormalizeCurve(curve);
            float timer = Time.time;

            // 指定時間内は毎フレーム経過率を更新し、Pause中だけ経過時間の基準を後ろへずらす。
            while (Time.time <= timer + d)
            {
                // Pause中は補間値を進めず、キャンセルを受け取れるフレーム待機だけを行う。
                if (isPaused())
                {
                    timer += Time.deltaTime;
                    await UnityEngine.Awaitable.NextFrameAsync(token);
                    continue;
                }

                float elapsed = Time.time - timer;
                float t = Mathf.Clamp01(elapsed / d);

                // カーブの値は、開始値から終了値までの割合として扱う。0から1の外へ出る値も反映する。
                float ratio = curve?.Evaluate(t) ?? t;

                // action未指定は通知だけを省略し、時間待機自体は継続する既存契約を維持する。
                action?.Invoke(interpolate(s, e, ratio));
                await UnityEngine.Awaitable.NextFrameAsync(token);
            }

            // フレーム間隔による端数にかかわらず、正常完了時は終了値を必ず通知する。
            action?.Invoke(e);
        }

        /// <summary>
        ///     カーブのキー時刻を0から1へ正規化する。
        /// </summary>
        /// <param name="curve"> 正規化するAnimationCurve。 </param>
        /// <returns> 最後のキー時刻が1になるカーブ。キーが無い場合はnull。 </returns>
        private static AnimationCurve NormalizeCurve(AnimationCurve curve)
        {
            // カーブ未指定またはキー無しの場合は、呼び出し元で線形補間へ切り替えられるnullを返す。
            if (curve == null || curve.length == 0) { return null; }

            // 最後のキー時刻を基準にし、元カーブを変更せず正規化した複製を作る。
            float maxTime = curve.keys[curve.length - 1].time;

            // 全てのキーが時刻0以下のカーブは時刻で割れない。0から1の間は最後の値になるため、そのまま使う。
            if (maxTime <= 0f) { return curve; }

            AnimationCurve normalizedCurve = new();

            // キーの値と接線を維持し、時刻だけを0から1の範囲へ変換する。
            foreach (Keyframe key in curve.keys)
            {
                float normalizedTime = key.time / maxTime;
                Keyframe normalizedKey = new(normalizedTime, key.value, key.inTangent, key.outTangent);
                normalizedCurve.AddKey(normalizedKey);
            }

            return normalizedCurve;
        }

        #endregion
    }
}
