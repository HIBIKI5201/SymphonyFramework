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
            _gameObject = CreateInactiveComponent(out Target target);

            _gameObject.SetActive(true);
            yield return null;
            yield return null;

            Assert.That(Partitura.TryGet(out Target registered), Is.True);
            Assert.That(registered, Is.SameAs(target));

            _gameObject.SetActive(false);

            Assert.That(Partitura.IsRegistered<Target>(), Is.False);
        }

        /// <summary> どの段階で有効化しても、同じGameObjectのStartより前に登録が反映される。 </summary>
        [UnityTest]
        public IEnumerator Component_EnabledInAnyPhase_RegistersBeforeStart([Values] SpawnPhaseEnum phase)
        {
            _gameObject = CreateInactiveComponent(out Target target);
            StartObserver observer = _gameObject.AddComponent<StartObserver>();
            GameObject activatorObject = new("Activator");
            try
            {
                Activator activator = activatorObject.AddComponent<Activator>();
                activator.Phase = phase;
                activator.Subject = _gameObject;

                float deadline = Time.realtimeSinceStartup + START_TIMEOUT_SECONDS;
                while (!observer.IsStarted && Time.realtimeSinceStartup < deadline) { yield return null; }
            }
            finally
            {
                Object.DestroyImmediate(activatorObject);
            }

            Assert.That(observer.IsStarted, Is.True);
            Assert.That(observer.RegisteredAtStart, Is.SameAs(target));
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

        private const float START_TIMEOUT_SECONDS = 5f;

        /// <summary> 有効化の前に対象を設定するため、無効なGameObjectで組み立てる。 </summary>
        private static GameObject CreateInactiveComponent(out Target target)
        {
            GameObject gameObject = new("Partitura Component");
            gameObject.SetActive(false);
            target = gameObject.AddComponent<Target>();
            PartituraModule.Component component = gameObject.AddComponent<PartituraModule.Component>();
            typeof(PartituraModule.Component)
                .GetField("_target", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(component, target);
            return gameObject;
        }

        /// <summary> GameObjectを有効化する段階。 </summary>
        public enum SpawnPhaseEnum
        {
            FixedUpdate,
            Update,
            LateUpdate,
            Coroutine,
        }

        /// <summary> 指定した段階で対象を1回だけ有効化する。 </summary>
        internal sealed class Activator : MonoBehaviour
        {
            internal SpawnPhaseEnum Phase { get; set; }

            internal GameObject Subject { get; set; }

            private IEnumerator Start()
            {
                yield return null;
                ActivateIf(SpawnPhaseEnum.Coroutine);
            }

            private void FixedUpdate() => ActivateIf(SpawnPhaseEnum.FixedUpdate);

            private void Update() => ActivateIf(SpawnPhaseEnum.Update);

            private void LateUpdate() => ActivateIf(SpawnPhaseEnum.LateUpdate);

            private void ActivateIf(SpawnPhaseEnum phase)
            {
                if (Phase == phase && !Subject.activeSelf) { Subject.SetActive(true); }
            }
        }

        /// <summary> Startの時点の登録を記録する。どの段階からもStartが呼ばれるよう、各段階の処理を持つ。 </summary>
        internal sealed class StartObserver : MonoBehaviour
        {
            internal bool IsStarted { get; private set; }

            internal Target RegisteredAtStart { get; private set; }

            private void Start()
            {
                Partitura.TryGet(out Target registered);
                RegisteredAtStart = registered;
                IsStarted = true;
            }

            private void FixedUpdate() { }

            private void Update() { }

            private void LateUpdate() { }
        }

        /// <summary> 登録の対象。 </summary>
        internal sealed class Target : MonoBehaviour { }
    }
}
