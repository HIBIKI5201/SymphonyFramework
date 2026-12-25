using System;

using UnityEngine;

namespace SymphonyFramework.Utility
{
    /// <summary>
    ///     型ごとの補間処理を、値のボックス化なしで選ぶ。
    /// </summary>
    /// <typeparam name="T"> 補間する値の型。 </typeparam>
    internal static class TweenInterpolator<T> where T : struct
    {
        #region 外部向けAPI

        /// <summary> 開始値、終了値、割合から補間値を求める処理。未対応の型ではnull。 </summary>
        /// <remarks> 割合は0から1に制限しない。 </remarks>
        internal static readonly Func<T, T, float, T> Interpolate = Create();

        #endregion

        #region 内部処理

        /// <summary>
        ///     型に対応する補間処理を選ぶ。
        /// </summary>
        /// <returns> 補間処理。未対応の型ではnull。 </returns>
        private static Func<T, T, float, T> Create()
        {
            // 型ごとに最初の1回だけ選び、フレームごとの補間では型の判定も変換も行わない。
            Delegate interpolate = default(T) switch
            {
                int => new Func<int, int, float, int>(
                    static (s, e, t) => Mathf.RoundToInt(Mathf.LerpUnclamped(s, e, t))),
                float => new Func<float, float, float, float>(Mathf.LerpUnclamped),
                Vector2 => new Func<Vector2, Vector2, float, Vector2>(Vector2.LerpUnclamped),
                Vector3 => new Func<Vector3, Vector3, float, Vector3>(Vector3.LerpUnclamped),
                Quaternion => new Func<Quaternion, Quaternion, float, Quaternion>(Quaternion.LerpUnclamped),
                Color => new Func<Color, Color, float, Color>(Color.LerpUnclamped),
                _ => null
            };

            return (Func<T, T, float, T>)interpolate;
        }

        #endregion
    }
}
