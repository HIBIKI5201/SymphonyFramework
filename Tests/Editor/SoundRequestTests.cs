using System;

using NUnit.Framework;

using SymphonyFramework.SonorityModule;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     再生の指定が、鳴らせない値を受け付けないことを検証する。
    /// </summary>
    public sealed class SoundRequestTests
    {
        /// <summary> 省略した項目は、元の音をそのまま1回鳴らす値になる。 </summary>
        [Test]
        public void Constructor_OnlyNames_UsesDefaults()
        {
            SoundRequest request = new("SE", "Jump");

            Assert.That(request.GroupName, Is.EqualTo("SE"));
            Assert.That(request.Key, Is.EqualTo("Jump"));
            Assert.That(request.Volume, Is.EqualTo(1f));
            Assert.That(request.Pitch, Is.EqualTo(1f));
            Assert.That(request.IsLoop, Is.False);
        }

        /// <summary> グループ名とキーは省略できない。 </summary>
        [TestCase(null, "Jump")]
        [TestCase("", "Jump")]
        [TestCase("SE", null)]
        [TestCase("SE", "")]
        public void Constructor_EmptyName_Throws(string groupName, string key)
        {
            Assert.Throws<ArgumentException>(() => new SoundRequest(groupName, key));
        }

        /// <summary> 範囲外とNaNの音量を拒否する。 </summary>
        [TestCase(-0.1f)]
        [TestCase(1.1f)]
        [TestCase(float.NaN)]
        public void Constructor_InvalidVolume_Throws(float volume)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SoundRequest("SE", "Jump", volume));
        }

        /// <summary> 0以下と有限でない高さを拒否する。 </summary>
        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void Constructor_InvalidPitch_Throws(float pitch)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SoundRequest("SE", "Jump", 1f, pitch));
        }
    }
}
