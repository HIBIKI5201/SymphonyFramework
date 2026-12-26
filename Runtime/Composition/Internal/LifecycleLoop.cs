using System;
using System.Collections.Generic;

using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;

namespace SymphonyFramework.Composition
{
    /// <summary>
    ///     UnityのPlayerLoopへ、OnEnableとStartの間で実行されるフレームワークの同期フェーズを挿入する。
    /// </summary>
    /// <remarks>
    ///     <see cref="Orchestrator"/>だけが呼び出す。Unityは各オブジェクトの<c>Start</c>を、最初に訪れた
    ///     スクリプト実行の段階で呼ぶ。Playerの最初のシーンでは<see cref="Update"/>より前に、
    ///     Updateなどの中で有効化した場合は、その直後の遅延実行の段階になる。
    ///     そのため、<c>Start</c>を呼びうるすべての段階の直前へ挿入する。
    /// </remarks>
    internal static class LifecycleLoop
    {
        #region 外部向けAPI

        /// <summary> フレームワークの同期フェーズがPlayerLoopへ挿入済みかどうか。 </summary>
        internal static bool IsInstalled { get; private set; }

        /// <summary>
        ///     <paramref name="tick"/>を、<c>Start</c>を呼びうる各段階の直前へ挿入する。
        /// </summary>
        /// <param name="tick"> Start呼び出しの直前に実行するcallback。1フレームに複数回呼ばれる。 </param>
        /// <exception cref="ArgumentNullException"> <paramref name="tick"/>がnullの場合。 </exception>
        /// <exception cref="InvalidOperationException">
        ///     <see cref="Update.ScriptRunBehaviourUpdate"/>がPlayerLoopから見つからない場合。
        ///     ほかの段階は、利用側がPlayerLoopから外していれば<c>Start</c>も呼ばれないため、無くても続ける。
        /// </exception>
        /// <remarks> Domain Reload無効での再初期化に備え、多重挿入を避けるため必ず一度<see cref="Uninstall"/>してから積み直す。 </remarks>
        internal static void Install(PlayerLoopSystem.UpdateFunction tick)
        {
            if (tick == null) { throw new ArgumentNullException(nameof(tick)); }

            // 前回挿入分が残っていると同じtickが二重に走るため、必ず取り除いてから積み直す。
            Uninstall();

            PlayerLoopSystem rootLoop = PlayerLoop.GetCurrentPlayerLoop();
            bool isInsertedBeforeUpdate = false;
            foreach ((Type phase, Type runner) in _startRunners)
            {
                bool isInserted = TryInsertBefore(ref rootLoop, phase, runner, tick);
                if (runner == typeof(Update.ScriptRunBehaviourUpdate)) { isInsertedBeforeUpdate = isInserted; }
            }

            if (!isInsertedBeforeUpdate)
            {
                throw new InvalidOperationException(
                    $"{nameof(Update)}.{nameof(Update.ScriptRunBehaviourUpdate)}が見つからず、"
                    + $"フレームワークの同期フェーズを挿入できませんでした。");
            }

            PlayerLoop.SetPlayerLoop(rootLoop);
            IsInstalled = true;
        }

        /// <summary>
        ///     挿入済みの同期フェーズをPlayerLoopから取り除く。
        /// </summary>
        /// <remarks> 未挿入の場合は何もしない。 </remarks>
        internal static void Uninstall()
        {
            if (!IsInstalled) { return; }

            PlayerLoopSystem rootLoop = PlayerLoop.GetCurrentPlayerLoop();
            RemoveInsertedSystem(ref rootLoop);
            PlayerLoop.SetPlayerLoop(rootLoop);
            IsInstalled = false;
        }

        #endregion

        #region 内部処理

        /// <summary> Startを呼びうる段階と、それが属するPlayerLoopの最上位の区分。 </summary>
        private static readonly (Type Phase, Type Runner)[] _startRunners =
        {
            (typeof(EarlyUpdate), typeof(EarlyUpdate.ScriptRunDelayedStartupFrame)),
            (typeof(FixedUpdate), typeof(FixedUpdate.ScriptRunBehaviourFixedUpdate)),
            (typeof(FixedUpdate), typeof(FixedUpdate.ScriptRunDelayedFixedFrameRate)),
            (typeof(Update), typeof(Update.ScriptRunBehaviourUpdate)),
            (typeof(Update), typeof(Update.ScriptRunDelayedDynamicFrameRate)),
            (typeof(PreLateUpdate), typeof(PreLateUpdate.ScriptRunBehaviourLateUpdate)),
            (typeof(PostLateUpdate), typeof(PostLateUpdate.ScriptRunDelayedDynamicFrameRate)),
        };

        /// <summary> 挿入したノードを識別するためだけのマーカー型。 </summary>
        private struct LifecycleSystem
        {
        }

        /// <summary>
        ///     <paramref name="phase"/>の配下を探し、<paramref name="runner"/>の直前へ
        ///     <paramref name="tick"/>を持つノードを挿入する。
        /// </summary>
        /// <returns> 挿入できた場合はtrue。 </returns>
        private static bool TryInsertBefore(
            ref PlayerLoopSystem rootLoop,
            Type phase,
            Type runner,
            PlayerLoopSystem.UpdateFunction tick)
        {
            PlayerLoopSystem[] topSystems = rootLoop.subSystemList;
            if (topSystems == null) { return false; }

            int phaseIndex = Array.FindIndex(topSystems, system => system.type == phase);
            if (phaseIndex < 0 || topSystems[phaseIndex].subSystemList == null) { return false; }

            List<PlayerLoopSystem> children = new(topSystems[phaseIndex].subSystemList);
            int runnerIndex = children.FindIndex(system => system.type == runner);
            if (runnerIndex < 0) { return false; }

            children.Insert(runnerIndex, new PlayerLoopSystem
            {
                type = typeof(LifecycleSystem),
                updateDelegate = tick,
            });
            topSystems[phaseIndex].subSystemList = children.ToArray();
            return true;
        }

        /// <summary>
        ///     PlayerLoopの各区分の配下から、挿入済みのマーカー型を持つノードをすべて取り除く。
        /// </summary>
        private static void RemoveInsertedSystem(ref PlayerLoopSystem rootLoop)
        {
            PlayerLoopSystem[] topSystems = rootLoop.subSystemList;
            if (topSystems == null) { return; }

            for (int i = 0; i < topSystems.Length; i++)
            {
                PlayerLoopSystem[] children = topSystems[i].subSystemList;
                if (children == null) { continue; }

                topSystems[i].subSystemList =
                    Array.FindAll(children, child => child.type != typeof(LifecycleSystem));
            }
        }

        #endregion
    }
}
