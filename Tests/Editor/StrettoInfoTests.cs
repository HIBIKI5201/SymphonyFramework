using NUnit.Framework;

using SymphonyFramework.AttaccaModule;

namespace SymphonyFramework.Tests
{
    /// <summary> StrettoInfoの保持値と等値性を検証する。 </summary>
    public sealed class StrettoInfoTests
    {
        /// <summary> 既定値でも、シーン名の一覧はnullにならない。 </summary>
        [Test]
        public void Default_SceneNames_AreEmpty()
        {
            StrettoInfo info = default;

            Assert.That(info.FromSceneNames, Is.Empty);
            Assert.That(info.ToSceneNames, Is.Empty);
        }

        /// <summary> 別の一覧でも、内容が同じなら同値と判定する。 </summary>
        [Test]
        public void Equals_SameContents_ReturnsTrue()
        {
            StrettoInfo left = Create("Stage2");
            StrettoInfo right = Create("Stage2");

            Assert.That(left == right, Is.True);
            Assert.That(left.GetHashCode(), Is.EqualTo(right.GetHashCode()));
        }

        /// <summary> シーン名が違えば別の値と判定する。 </summary>
        [Test]
        public void Equals_DifferentSceneName_ReturnsFalse()
        {
            Assert.That(Create("Stage2") != Create("Stage3"), Is.True);
        }

        /// <summary> 次のシーン名だけを変えたスナップショットを作る。 </summary>
        /// <param name="to"> 次のシーン名。 </param>
        private static StrettoInfo Create(string to) =>
            new(StrettoStateEnum.Ready, 0.5f, CrossLoadOrderEnum.Overlap, new[] { "Stage1" }, new[] { to });
    }
}
