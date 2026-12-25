using System;

using NUnit.Framework;

using SymphonyFramework.AttaccaModule;

namespace SymphonyFramework.Tests
{
    /// <summary> Strettoの入力検証と、値としての等値性を検証する。 </summary>
    public sealed class StrettoTests
    {
        /// <summary> constructorへ渡した前後のシーンと順序を保持する。 </summary>
        [Test]
        public void Constructor_ValidValues_StoresValues()
        {
            Stretto stretto = new(
                new Movimento("Stage1"),
                new Movimento("Stage2", 10),
                CrossLoadOrderEnum.UnloadFirst);

            Assert.That(stretto.FromMovimento, Is.EqualTo(new Movimento("Stage1")));
            Assert.That(stretto.ToMovimento, Is.EqualTo(new Movimento("Stage2", 10)));
            Assert.That(stretto.Order, Is.EqualTo(CrossLoadOrderEnum.UnloadFirst));
        }

        /// <summary> 順序を省くとLoadFirstになる。 </summary>
        [Test]
        public void Constructor_OrderOmitted_UsesLoadFirst()
        {
            Stretto stretto = new(new Movimento("Stage1"), new Movimento("Stage2"));

            Assert.That(stretto.Order, Is.EqualTo(CrossLoadOrderEnum.LoadFirst));
        }

        /// <summary> 未初期化のMovimentoは、前後のどちらでも拒否する。 </summary>
        [Test]
        public void Constructor_DefaultMovimento_Throws()
        {
            Assert.Throws<ArgumentException>(() => new Stretto(default, new Movimento("Stage2")));
            Assert.Throws<ArgumentException>(() => new Stretto(new Movimento("Stage1"), default));
        }

        /// <summary> 優先度だけが違っても、同じシーンへの切り替えは拒否する。 </summary>
        [Test]
        public void Constructor_SameSceneWithDifferentPriority_Throws()
        {
            Assert.Throws<ArgumentException>(
                () => new Stretto(new Movimento("Stage1", 1), new Movimento("Stage1", 10)));
        }

        /// <summary> 定義されていない順序を拒否する。 </summary>
        /// <param name="order"> 定義の範囲外の値。 </param>
        [TestCase(-1)]
        [TestCase(4)]
        public void Constructor_UndefinedOrder_Throws(int order)
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new Stretto(
                    new Movimento("Stage1"),
                    new Movimento("Stage2"),
                    (CrossLoadOrderEnum)order));
        }

        /// <summary> 内容が一致するStrettoを同値と判定する。 </summary>
        [Test]
        public void Equals_SameValues_ReturnsTrue()
        {
            Stretto left = new(new Movimento("Stage1"), new Movimento("Stage2", 1));
            Stretto right = new(new Movimento("Stage1"), new Movimento("Stage2", 1));

            Assert.That(left == right, Is.True);
            Assert.That(left.GetHashCode(), Is.EqualTo(right.GetHashCode()));
        }

        /// <summary> 順序が違うStrettoを別の値と判定する。 </summary>
        [Test]
        public void Equals_DifferentOrder_ReturnsFalse()
        {
            Stretto left = new(new Movimento("Stage1"), new Movimento("Stage2"));
            Stretto right = new(
                new Movimento("Stage1"),
                new Movimento("Stage2"),
                CrossLoadOrderEnum.Overlap);

            Assert.That(left != right, Is.True);
        }
    }
}
