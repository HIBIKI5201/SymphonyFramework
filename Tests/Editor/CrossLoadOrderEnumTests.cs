using NUnit.Framework;

using SymphonyFramework.AttaccaModule;

namespace SymphonyFramework.Tests
{
    /// <summary> 切り替え順序の値が、保存済みのデータと既定値の意味を保つことを検証する。 </summary>
    public sealed class CrossLoadOrderEnumTests
    {
        /// <summary> 数値はシリアライズされ得るため、割り当てを固定する。 </summary>
        /// <param name="order"> 検証する順序。 </param>
        /// <param name="expected"> 期待する数値。 </param>
        [TestCase(CrossLoadOrderEnum.LoadFirst, 0)]
        [TestCase(CrossLoadOrderEnum.UnloadFirst, 1)]
        [TestCase(CrossLoadOrderEnum.Parallel, 2)]
        [TestCase(CrossLoadOrderEnum.Overlap, 3)]
        public void Value_IsStable(CrossLoadOrderEnum order, int expected)
        {
            Assert.That((int)order, Is.EqualTo(expected));
        }

        /// <summary> 既定値は、失敗しても前のシーンが続く順序になる。 </summary>
        [Test]
        public void Default_IsLoadFirst()
        {
            Assert.That(default(CrossLoadOrderEnum), Is.EqualTo(CrossLoadOrderEnum.LoadFirst));
        }
    }
}
