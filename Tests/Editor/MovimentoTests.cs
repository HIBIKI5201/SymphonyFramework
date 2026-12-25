using System;

using NUnit.Framework;

using SymphonyFramework.AttaccaModule;

namespace SymphonyFramework.Tests
{
    /// <summary> Movimentoの入力検証と値としての等値性を検証する。 </summary>
    public sealed class MovimentoTests
    {
        /// <summary> constructorへ渡したScene名と優先度を保持する。 </summary>
        [Test]
        public void Constructor_ValidValues_StoresValues()
        {
            var request = new Movimento("Game", 10);

            Assert.That(request.SceneName, Is.EqualTo("Game"));
            Assert.That(request.Priority, Is.EqualTo(10));
        }

        /// <summary> null、空、空白のScene名を拒否する。 </summary>
        /// <param name="sceneName"> 無効なScene名。 </param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Constructor_InvalidSceneName_Throws(string sceneName)
        {
            Assert.Throws<ArgumentException>(() => new Movimento(sceneName));
        }

        /// <summary> Scene名と優先度が一致するRequestを同値と判定する。 </summary>
        [Test]
        public void Equals_SameSceneNameAndPriority_ReturnsTrue()
        {
            var left = new Movimento("Game", 3);
            var right = new Movimento("Game", 3);

            Assert.That(left, Is.EqualTo(right));
            Assert.That(left == right, Is.True);
        }

        /// <summary> 優先度が異なるRequestを別の値と判定する。 </summary>
        [Test]
        public void Equals_DifferentPriority_ReturnsFalse()
        {
            var left = new Movimento("Game", 1);
            var right = new Movimento("Game", 2);

            Assert.That(left, Is.Not.EqualTo(right));
            Assert.That(left != right, Is.True);
        }

#pragma warning disable CS0618 // 改名前のLoadRequestからの転送そのものを検証する。
        /// <summary> 非推奨の LoadRequest は同じ値の Movimento へ変換できる。 </summary>
        [Test]
        public void ObsoleteLoadRequest_ConvertsToMovimento()
        {
            Movimento movimento = new LoadRequest("Game", 10);

            Assert.That(movimento, Is.EqualTo(new Movimento("Game", 10)));
            Assert.That(new LoadRequest("Game", 10), Is.EqualTo(new LoadRequest("Game", 10)));
        }

        /// <summary> 非推奨の LoadRequest を受け取るロードも、Movimento と同じ検証で拒否する。 </summary>
        [Test]
        public void ObsoleteLoadAsync_InvalidRequests_Throws()
        {
            Attacca.Initialize();
            try
            {
                Assert.Throws<ArgumentNullException>(() => Attacca.LoadAsync((LoadRequest[])null));
                Assert.Throws<ArgumentException>(() => Attacca.LoadAsync(new[] { default(LoadRequest) }));
                Assert.Throws<ArgumentException>(() => Attacca.LoadAsync(default(LoadRequest)));
            }
            finally
            {
                Attacca.ResetRuntimeState();
            }
        }
#pragma warning restore CS0618
    }
}
