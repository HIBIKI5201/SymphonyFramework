using NUnit.Framework;

using SymphonyFramework.SonorityModule;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     ハンドルの有効性と等価性を検証する。
    /// </summary>
    public sealed class SoundHandleTests
    {
        /// <summary> 既定値は、どの音も指さない無効なハンドルになる。 </summary>
        [Test]
        public void Default_IsInvalid()
        {
            Assert.That(default(SoundHandle).IsValid, Is.False);
        }

        /// <summary> 番号が同じハンドルだけが等しい。 </summary>
        [Test]
        public void Equals_ComparesId()
        {
            SoundHandle first = new(1);

            Assert.That(first == new SoundHandle(1), Is.True);
            Assert.That(first != new SoundHandle(2), Is.True);
            Assert.That(first.GetHashCode(), Is.EqualTo(new SoundHandle(1).GetHashCode()));
        }
    }
}
