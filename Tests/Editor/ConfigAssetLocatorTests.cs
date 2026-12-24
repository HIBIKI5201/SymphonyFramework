using System;
using System.Linq;

using NUnit.Framework;

using SymphonyFramework.Config;
using SymphonyFramework.Editor;

using UnityEditor;

using UnityEngine;

namespace SymphonyFramework.Tests
{
    /// <summary> Runtime設定アセットの特定と、ビルドへの同梱の登録を検証する。 </summary>
    public sealed class ConfigAssetLocatorTests
    {
        /// <summary> 初期化済みのEditorでは、すべてのRuntime設定が1つに定まる。 </summary>
        [Test]
        public void Find_RuntimeConfigTypes_ReturnsPersistentAsset()
        {
            foreach (Type type in ConfigAssetLocator.RuntimeConfigTypes)
            {
                ScriptableObject config = ConfigAssetLocator.Find(type);

                Assert.That(config, Is.Not.Null, type.Name);
                Assert.That(EditorUtility.IsPersistent(config), Is.True, type.Name);
                Assert.That(ConfigAssetLocator.Exists(type), Is.True, type.Name);
            }
        }

        /// <summary> Runtimeからの取得も、Editorと同じアセットを返す。 </summary>
        /// <remarks> メモリ上に別のインスタンスがあっても、作りかけのものを設定として使わない。 </remarks>
        [Test]
        public void GetConfig_TemporaryInstanceExists_ReturnsAsset()
        {
            AudioConfig temporary = ScriptableObject.CreateInstance<AudioConfig>();
            try
            {
                Assert.That(
                    ConfigProvider.GetConfig<AudioConfig>(),
                    Is.SameAs(ConfigAssetLocator.Find<AudioConfig>()));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temporary);
            }
        }

        /// <summary> Resourcesの既定の場所は登録せず、それ以外は登録する。 </summary>
        [Test]
        public void RequiresRegistration_LegacyPath_IsFalse()
        {
            Type type = typeof(AudioConfig);

            Assert.That(ConfigAssetLocator.RequiresRegistration(ConfigAssetLocator.GetLegacyPath(type), type), Is.False);
            Assert.That(ConfigAssetLocator.RequiresRegistration(ConfigAssetLocator.GetDefaultPath(type), type), Is.True);
            Assert.That(ConfigAssetLocator.RequiresRegistration("Assets/Game/Audio.asset", type), Is.True);
            Assert.That(ConfigAssetLocator.RequiresRegistration(string.Empty, type), Is.False);
        }

        /// <summary> 登録が要る設定は、すべてPreloaded Assetsに入っている。 </summary>
        [Test]
        public void SyncRegistration_AfterCall_ConfigsAreBundled()
        {
            ConfigAssetLocator.SyncRegistration();
            UnityEngine.Object[] preloadedAssets = PlayerSettings.GetPreloadedAssets();

            foreach (Type type in ConfigAssetLocator.RuntimeConfigTypes)
            {
                ScriptableObject config = ConfigAssetLocator.Find(type);
                if (!ConfigAssetLocator.RequiresRegistration(AssetDatabase.GetAssetPath(config), type)) { continue; }

                Assert.That(preloadedAssets.Contains(config), Is.True, type.Name);
            }
        }

        /// <summary> 登録が済んでいれば、2回目は何も書き換えない。 </summary>
        [Test]
        public void SyncRegistration_CalledTwice_DoesNotChangeAgain()
        {
            ConfigAssetLocator.SyncRegistration();

            Assert.That(ConfigAssetLocator.SyncRegistration(), Is.False);
        }
    }
}
