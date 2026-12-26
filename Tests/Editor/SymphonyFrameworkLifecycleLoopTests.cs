using System;
using System.Linq;

using NUnit.Framework;

using SymphonyFramework.Composition;

using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;

namespace SymphonyFramework.Tests
{
    /// <summary> PlayerLoopへの同期フェーズ挿入・除去を検証する。 </summary>
    public sealed class SymphonyFrameworkLifecycleLoopTests
    {
        /// <summary> PlayerLoopはプロセス全体で共有されるため、テストごとに必ず後始末する。 </summary>
        [TearDown]
        public void TearDown()
        {
            LifecycleLoop.Uninstall();
        }

        /// <summary> Startを呼びうるすべての段階の直前に、挿入したノードが位置する。 </summary>
        [TestCase(typeof(EarlyUpdate), typeof(EarlyUpdate.ScriptRunDelayedStartupFrame))]
        [TestCase(typeof(FixedUpdate), typeof(FixedUpdate.ScriptRunBehaviourFixedUpdate))]
        [TestCase(typeof(FixedUpdate), typeof(FixedUpdate.ScriptRunDelayedFixedFrameRate))]
        [TestCase(typeof(Update), typeof(Update.ScriptRunBehaviourUpdate))]
        [TestCase(typeof(Update), typeof(Update.ScriptRunDelayedDynamicFrameRate))]
        [TestCase(typeof(PreLateUpdate), typeof(PreLateUpdate.ScriptRunBehaviourLateUpdate))]
        [TestCase(typeof(PostLateUpdate), typeof(PostLateUpdate.ScriptRunDelayedDynamicFrameRate))]
        public void Install_InsertsSystemImmediatelyBeforeStartRunner(Type phase, Type runner)
        {
            LifecycleLoop.Install(() => { });

            PlayerLoopSystem[] children = GetChildren(phase);
            int runnerIndex = Array.FindIndex(children, child => child.type == runner);

            Assert.That(runnerIndex, Is.GreaterThan(0));
            Assert.That(IsInserted(children[runnerIndex - 1]), Is.True);
        }

        /// <summary> 二重Installでもノードは段階ごとに1個だけになる。 </summary>
        [Test]
        public void Install_CalledTwice_DoesNotDuplicateSystem()
        {
            LifecycleLoop.Install(() => { });
            LifecycleLoop.Install(() => { });

            Assert.That(FindInsertedSystems().Length, Is.EqualTo(START_RUNNER_COUNT));
        }

        /// <summary> UninstallでPlayerLoopから除去される。 </summary>
        [Test]
        public void Uninstall_RemovesInsertedSystem()
        {
            LifecycleLoop.Install(() => { });

            LifecycleLoop.Uninstall();

            Assert.That(FindInsertedSystems(), Is.Empty);
            Assert.That(LifecycleLoop.IsInstalled, Is.False);
        }

        /// <summary> 未挿入状態でのUninstallは例外を投げない。 </summary>
        [Test]
        public void Uninstall_WithoutInstall_DoesNothing()
        {
            Assert.DoesNotThrow(() => LifecycleLoop.Uninstall());
        }

        /// <summary> 挿入したどのノードのdelegateを呼んでもtickが実行される。 </summary>
        [Test]
        public void Install_InvokesTickFromEveryInsertedSystem()
        {
            int callCount = 0;
            LifecycleLoop.Install(() => callCount++);

            foreach (PlayerLoopSystem system in FindInsertedSystems()) { system.updateDelegate.Invoke(); }

            Assert.That(callCount, Is.EqualTo(START_RUNNER_COUNT));
        }

        private const int START_RUNNER_COUNT = 7;

        private static PlayerLoopSystem[] FindInsertedSystems() =>
            PlayerLoop.GetCurrentPlayerLoop().subSystemList
                .SelectMany(phase => phase.subSystemList ?? Array.Empty<PlayerLoopSystem>())
                .Where(IsInserted)
                .ToArray();

        private static bool IsInserted(PlayerLoopSystem system) => system.type?.Name == "LifecycleSystem";

        private static PlayerLoopSystem[] GetChildren(Type phase) =>
            PlayerLoop.GetCurrentPlayerLoop().subSystemList
                .Single(system => system.type == phase)
                .subSystemList;
    }
}
