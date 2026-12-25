using System.Collections;
using System.Reflection;

using NUnit.Framework;

using SymphonyFramework.PartituraModule;

using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SymphonyFramework.Tests
{
    /// <summary> Componentの自動登録と、シーンのアンロードに伴う登録の掃除を検証する。 </summary>
    public sealed class PartituraComponentRuntimeTests
    {
        /// <summary> テストで作ったGameObjectと登録を残さない。 </summary>
        [TearDown]
        public void TearDown()
        {
            if (_gameObject != null) { Object.DestroyImmediate(_gameObject); }
        }

        private GameObject _gameObject;

        /// <summary> Inspectorの再検証を経なくても、対象の実際の型で登録し、無効化で解除する。 </summary>
        [UnityTest]
        public IEnumerator Component_EnabledAndDisabled_RegistersByActualType()
        {
            // 有効化の前に対象を設定するため、無効なGameObjectで組み立てる。
            _gameObject = new GameObject("Partitura Component");
            _gameObject.SetActive(false);
            Target target = _gameObject.AddComponent<Target>();
            PartituraModule.Component component = _gameObject.AddComponent<PartituraModule.Component>();
            typeof(PartituraModule.Component)
                .GetField("_target", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(component, target);

            _gameObject.SetActive(true);
            yield return null;
            yield return null;

            Assert.That(Partitura.TryGet(out Target registered), Is.True);
            Assert.That(registered, Is.SameAs(target));

            _gameObject.SetActive(false);

            Assert.That(Partitura.IsRegistered<Target>(), Is.False);
        }

        /// <summary> 解除せずにシーンをアンロードしても、破棄済みの登録を残さない。 </summary>
        [UnityTest]
        public IEnumerator SceneUnloaded_DestroyedRegistration_IsRemoved()
        {
            Scene scene = SceneManager.CreateScene("Partitura Unload Test");
            GameObject sceneObject = new("Scene Target");
            SceneManager.MoveGameObjectToScene(sceneObject, scene);
            Partitura.Register(sceneObject.AddComponent<Target>());

            yield return SceneManager.UnloadSceneAsync(scene);
            yield return null;

            Assert.That(Partitura.TryGetRegistrationInfo(typeof(Target), out _), Is.False);
        }

        /// <summary> 登録の対象。 </summary>
        internal sealed class Target : MonoBehaviour { }
    }
}
