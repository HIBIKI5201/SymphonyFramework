using NUnit.Framework;

using SymphonyFramework.AttaccaModule;

namespace SymphonyFramework.Tests
{
    /// <summary> StrettoStateEnumの公開値を検証する。 </summary>
    public sealed class StrettoStateEnumTests
    {
        /// <summary> 保存や比較に使われても値がずれないよう、番号を固定する。 </summary>
        /// <param name="state"> 検証する段階。 </param>
        /// <param name="expected"> 期待する番号。 </param>
        [TestCase(StrettoStateEnum.Preparing, 0)]
        [TestCase(StrettoStateEnum.Ready, 1)]
        [TestCase(StrettoStateEnum.Entering, 2)]
        [TestCase(StrettoStateEnum.Entered, 3)]
        [TestCase(StrettoStateEnum.Completing, 4)]
        [TestCase(StrettoStateEnum.Canceling, 5)]
        public void Value_Defined_IsStable(StrettoStateEnum state, int expected)
        {
            Assert.That((int)state, Is.EqualTo(expected));
        }
    }
}
