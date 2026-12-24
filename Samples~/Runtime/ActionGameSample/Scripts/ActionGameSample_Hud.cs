using SymphonyFramework.PartituraModule;

using UnityEngine;

namespace SymphonyFramework.Samples.ActionGameSample
{
    /// <summary>
    ///     プレイ中の情報を描く。
    /// </summary>
    /// <remarks>
    ///     両方のステージのSuiteに入っているシーンに置く。Suiteが保持し続けるため、
    ///     ステージを切り替えてもこのシーンはロードし直されない。
    /// </remarks>
    public sealed class ActionGameSample_Hud : MonoBehaviour, IInjectable<ActionGameSample_Session>
    {
        private ActionGameSample_Session _session;

        /// <inheritdoc />
        public void Inject(ActionGameSample_Session session) => _session = session;

        /// <summary> 残機、コイン、残り時間を画面の上に描く。 </summary>
        private void OnGUI()
        {
            if (_session == null) { return; }

            ActionGameSample_Gui.Begin();
            ActionGameSample_Gui.Label(
                new Rect(24f, 16f, 1232f, 48f),
                $"STAGE {_session.StageNumber}    残機 {_session.Lives}    コイン {_session.Coins}"
                + $"    残り {_session.RemainingSeconds:F0}秒",
                30,
                TextAnchor.UpperLeft);
            ActionGameSample_Gui.End();
        }
    }
}
