using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using SymphonyFramework.Utility;

using UnityEngine;

namespace SymphonyFramework.Tests
{
    /// <summary> Tweenの型ごとの補間と、時間を待たずに終わる場合の契約を検証する。 </summary>
    public sealed class TweenTests
    {
        /// <summary> 数値型は開始値から終了値までを割合で補間し、intは最も近い整数へ丸める。 </summary>
        [Test]
        public void Interpolate_Numbers_ReturnsValueBetweenStartAndEnd()
        {
            Assert.That(TweenInterpolator<float>.Interpolate(10f, 20f, 0.25f), Is.EqualTo(12.5f).Within(0.0001f));
            Assert.That(TweenInterpolator<int>.Interpolate(10, 20, 0.26f), Is.EqualTo(13));
        }

        /// <summary> Unityの構造体も、開始値を含めて補間する。 </summary>
        [Test]
        public void Interpolate_UnityStructs_IncludesStartValue()
        {
            Assert.That(
                TweenInterpolator<Vector2>.Interpolate(Vector2.one, Vector2.one * 3f, 0.5f) == Vector2.one * 2f,
                Is.True);
            Assert.That(
                TweenInterpolator<Vector3>.Interpolate(Vector3.one, Vector3.one * 3f, 0f) == Vector3.one,
                Is.True);
            Assert.That(
                TweenInterpolator<Color>.Interpolate(Color.black, Color.white, 0.5f) == new Color(0.5f, 0.5f, 0.5f, 1f),
                Is.True);
        }

        /// <summary> Quaternionも補間できる。 </summary>
        [Test]
        public void Interpolate_Quaternion_ReturnsRotationBetween()
        {
            Quaternion end = Quaternion.Euler(0f, 90f, 0f);

            Quaternion result = TweenInterpolator<Quaternion>.Interpolate(Quaternion.identity, end, 0.5f);

            Assert.That(Quaternion.Angle(result, Quaternion.Euler(0f, 45f, 0f)), Is.LessThan(0.1f));
        }

        /// <summary> 行き過ぎるカーブを表せるよう、割合を0から1へ制限しない。 </summary>
        [Test]
        public void Interpolate_RatioAboveOne_IsNotClamped()
        {
            Assert.That(TweenInterpolator<float>.Interpolate(10f, 20f, 1.5f), Is.EqualTo(25f).Within(0.0001f));
        }

        /// <summary> 補間を定義していない型はnullで知らせる。 </summary>
        [Test]
        public void Interpolate_UnsupportedType_IsNull()
        {
            Assert.That(TweenInterpolator<bool>.Interpolate, Is.Null);
        }

        /// <summary> 0以下とNaNの時間では、終了値だけを1回通知してその場で完了する。 </summary>
        /// <param name="duration"> 補間時間。 </param>
        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        public async Task Tweening_NonPositiveDuration_NotifiesEndValueOnce(float duration)
        {
            List<float> values = new();

            await Tween.Tweening(1f, values.Add, 5f, duration);

            Assert.That(values, Is.EqualTo(new[] { 5f }));
        }

        /// <summary> 時間が0でも、中断済みなら終了値を通知しない。 </summary>
        [Test]
        public void Tweening_ZeroDurationWithCanceledToken_ThrowsWithoutNotification()
        {
            using CancellationTokenSource source = new();
            source.Cancel();
            List<float> values = new();

            Assert.CatchAsync<System.OperationCanceledException>(
                async () => await Tween.Tweening(1f, values.Add, 5f, 0f, token: source.Token));
            Assert.That(values, Is.Empty);
        }
    }
}
