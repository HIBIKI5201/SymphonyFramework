using System.Collections;
using System.Threading.Tasks;

using NUnit.Framework;

using SymphonyFramework.AttaccaModule;
using SymphonyFramework.PartituraModule;

using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     実際のシーンで、ルートObjectを眠らせて起こす動作を検証する。
    /// </summary>
    public sealed class SceneDormancyRuntimeTests
    {
        /// <summary> 眠っている間はStartが走らず、起こした後に1回だけ走る。 </summary>
        [UnityTest]
        public IEnumerator SleepScene_BeforeStart_DelaysStartUntilWake()
        {
            DormancyProbe probe = CreateProbe(_previous);
            _loader.SleepScene(PREVIOUS);

            yield return null;
            yield return null;
            Assert.That(probe.StartCount, Is.Zero);

            _loader.WakeScene(PREVIOUS);
            yield return null;
            yield return null;
            Assert.That(probe.StartCount, Is.EqualTo(1));
        }

        /// <summary> 元から非アクティブなルートObjectは、起こしても非アクティブのまま残る。 </summary>
        [UnityTest]
        public IEnumerator WakeScene_InactiveRoot_StaysInactive()
        {
            GameObject active = CreateProbe(_previous).gameObject;
            GameObject inactive = CreateProbe(_previous).gameObject;
            inactive.SetActive(false);

            // 2回眠らせても、最初の記録が失われない。
            _loader.SleepScene(PREVIOUS);
            _loader.SleepScene(PREVIOUS);
            Assert.That(active.activeSelf, Is.False);

            _loader.WakeScene(PREVIOUS);
            Assert.That(active.activeSelf, Is.True);
            Assert.That(inactive.activeSelf, Is.False);
            yield return null;
        }

        /// <summary> 前のシーンを眠らせてから起こすと、同じ型の登録が次のシーンのものへ入れ替わる。 </summary>
        [UnityTest]
        public IEnumerator SleepThenWake_SameServiceType_ReplacesRegistration()
        {
            DormancyProbe previous = CreateProbe(_previous);
            Assert.That(Partitura.Get<DormancyProbe>(), Is.SameAs(previous));

            // 重なっている間の登録は拒まれ、眠らせても前のシーンの登録は残る。
            DormancyProbe next = CreateProbe(_next);
            _loader.SleepScene(NEXT);
            Assert.That(Partitura.Get<DormancyProbe>(), Is.SameAs(previous));

            _loader.SleepScene(PREVIOUS);
            _loader.WakeScene(NEXT);
            Assert.That(Partitura.Get<DormancyProbe>(), Is.SameAs(next));
            yield return null;
        }

        /// <summary> つなぎのシーンは1つだけ作られ、片付けると残らない。 </summary>
        [UnityTest]
        public IEnumerator BridgeScene_CreateTwiceThenRemove_LeavesNoScene()
        {
            int sceneCount = _loader.GetLoadedSceneNames().Count;
            _loader.CreateBridgeScene();
            _loader.CreateBridgeScene();
            Assert.That(_loader.GetLoadedSceneNames().Count, Is.EqualTo(sceneCount + 1));

            Task removing = _loader.RemoveBridgeSceneAsync();
            yield return new WaitUntil(() => removing.IsCompleted);

            Assert.That(removing.Exception, Is.Null);
            Assert.That(_loader.GetLoadedSceneNames().Count, Is.EqualTo(sceneCount));
        }

        /// <summary> 前後のシーンを空の状態で用意する。 </summary>
        [SetUp]
        public void SetUp()
        {
            _loader = new UnityLoader();
            _previous = SceneManager.CreateScene(PREVIOUS);
            _next = SceneManager.CreateScene(NEXT);
        }

        /// <summary> 作ったシーンを片付け、次のテストへ持ち越さない。 </summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            _loader.Dispose();
            yield return SceneManager.UnloadSceneAsync(_previous);
            yield return SceneManager.UnloadSceneAsync(_next);
        }

        private const string PREVIOUS = "SceneDormancyRuntimeTests.Previous";
        private const string NEXT = "SceneDormancyRuntimeTests.Next";

        private UnityLoader _loader;
        private Scene _previous;
        private Scene _next;

        /// <summary> 指定シーンのルートへ検証用Componentを置く。 </summary>
        /// <param name="scene"> 置き先のシーン。 </param>
        private static DormancyProbe CreateProbe(Scene scene)
        {
            GameObject root = new(nameof(DormancyProbe));
            SceneManager.MoveGameObjectToScene(root, scene);
            return root.AddComponent<DormancyProbe>();
        }

        /// <summary> 有効な間だけ自身を登録し、Startの回数を数える。 </summary>
        private sealed class DormancyProbe : MonoBehaviour
        {
            /// <summary> Startが走った回数。 </summary>
            internal int StartCount { get; private set; }

            /// <summary> 有効化に合わせて登録する。 </summary>
            private void OnEnable() => Partitura.Register(this, LifetimeEnum.Scene);

            /// <summary> 開始を記録する。 </summary>
            private void Start() => StartCount++;

            /// <summary> 無効化に合わせて解除する。 </summary>
            private void OnDisable() => Partitura.Unregister(this);
        }
    }
}
