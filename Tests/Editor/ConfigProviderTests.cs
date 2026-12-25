using NUnit.Framework;

using SymphonyFramework.Config;

using UnityEngine;

namespace SymphonyFramework.Tests
{
    /// <summary> Playerで使う設定アセットの参照の保持を検証する。 </summary>
    public sealed class ConfigProviderTests
    {
        private AudioConfig _config;

        /// <summary> 保持を空にし、テスト用の設定を作る。 </summary>
        [SetUp]
        public void SetUp()
        {
            ConfigProvider.ClearCache();
            _config = ScriptableObject.CreateInstance<AudioConfig>();
        }

        /// <summary> テスト用の設定を保持したままにしない。 </summary>
        [TearDown]
        public void TearDown()
        {
            ConfigProvider.ClearCache();
            if (_config) { Object.DestroyImmediate(_config); }
        }

        /// <summary> 2回目以降は探し直さない。 </summary>
        [Test]
        public void GetCached_CalledTwice_FindsOnce()
        {
            int findCount = 0;
            AudioConfig Find()
            {
                findCount++;
                return _config;
            }

            Assert.That(ConfigProvider.GetCached(Find), Is.SameAs(_config));
            Assert.That(ConfigProvider.GetCached(Find), Is.SameAs(_config));
            Assert.That(findCount, Is.EqualTo(1));
        }

        /// <summary> 見つからなかった結果は保持せず、次に見つかれば返す。 </summary>
        [Test]
        public void GetCached_NotFound_FindsAgain()
        {
            Assert.That(ConfigProvider.GetCached<AudioConfig>(() => null), Is.Null);
            Assert.That(ConfigProvider.GetCached(() => _config), Is.SameAs(_config));
        }

        /// <summary> 破棄された設定は返さず、探し直す。 </summary>
        [Test]
        public void GetCached_CachedConfigDestroyed_FindsAgain()
        {
            AudioConfig destroyed = ScriptableObject.CreateInstance<AudioConfig>();
            ConfigProvider.GetCached(() => destroyed);
            Object.DestroyImmediate(destroyed);

            Assert.That(ConfigProvider.GetCached(() => _config), Is.SameAs(_config));
        }

        /// <summary> 終了処理で保持を捨てた後は、探し直す。 </summary>
        [Test]
        public void ClearCache_AfterCached_FindsAgain()
        {
            ConfigProvider.GetCached(() => _config);

            ConfigProvider.ClearCache();

            Assert.That(ConfigProvider.GetCached<AudioConfig>(() => null), Is.Null);
        }
    }
}
