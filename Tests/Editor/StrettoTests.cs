using System;

using NUnit.Framework;

using SymphonyFramework.AttaccaModule;
using SymphonyFramework.SuiteModule;

using UnityEngine;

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
            Assert.Throws<ArgumentException>(() => new Stretto(default(Movimento), new Movimento("Stage2")));
            Assert.Throws<ArgumentException>(() => new Stretto(new Movimento("Stage1"), default(Movimento)));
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

        /// <summary> どのコンストラクタで作ったかを、前後それぞれ記録する。 </summary>
        [Test]
        public void Constructor_SuiteCombinations_RecordsKind()
        {
            Movimento scene = new("Title");

            Stretto suites = new(_town, _dungeon);
            Assert.That(suites.HasFromSuite && suites.HasToSuite, Is.True);
            Assert.That(suites.FromSuite, Is.SameAs(_town));
            Assert.That(suites.ToSuite, Is.SameAs(_dungeon));

            Stretto toSuite = new(scene, _town);
            Assert.That(toSuite.HasFromSuite, Is.False);
            Assert.That(toSuite.HasToSuite, Is.True);
            Assert.That(toSuite.FromMovimento, Is.EqualTo(scene));
            Assert.That(toSuite.ToMovimento, Is.EqualTo(default(Movimento)));

            Stretto fromSuite = new(_town, scene, CrossLoadOrderEnum.Parallel);
            Assert.That(fromSuite.HasFromSuite, Is.True);
            Assert.That(fromSuite.HasToSuite, Is.False);
            Assert.That(fromSuite.ToMovimento, Is.EqualTo(scene));
            Assert.That(fromSuite.Order, Is.EqualTo(CrossLoadOrderEnum.Parallel));
            Assert.That(fromSuite != toSuite, Is.True);
        }

        /// <summary> nullのSuiteと、同じアセットへの切り替えを拒否する。 </summary>
        [Test]
        public void Constructor_InvalidSuite_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new Stretto((SuiteAsset)null, _town));
            Assert.Throws<ArgumentNullException>(() => new Stretto(new Movimento("Title"), (SuiteAsset)null));
            Assert.Throws<ArgumentNullException>(() => new Stretto((SuiteAsset)null, new Movimento("Title")));
            Assert.Throws<ArgumentException>(() => new Stretto(_town, _town));
        }

        /// <summary> テストで使うSuiteを作る。 </summary>
        [SetUp]
        public void SetUp()
        {
            _town = ScriptableObject.CreateInstance<SuiteAsset>();
            _dungeon = ScriptableObject.CreateInstance<SuiteAsset>();
        }

        /// <summary> テストで作ったSuiteを破棄する。 </summary>
        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_town);
            UnityEngine.Object.DestroyImmediate(_dungeon);
        }

        private SuiteAsset _town;
        private SuiteAsset _dungeon;
    }
}
