using SymphonyFramework.PartituraModule;
using SymphonyFramework.Utility;

using UnityEngine;
using UnityEngine.InputSystem;

namespace SymphonyFramework.Samples.ActionGameSample
{
    /// <summary> タイトル画面。最高記録、音量、開始の操作を持つ。 </summary>
    public sealed class ActionGameSample_Title : MonoBehaviour,
        IInjectable<ActionGameSample_SaveData, ActionGameSample_Audio, ActionGameSample_Catalog>
    {
        private readonly SymphonyTaskCompletionSource _started = new();

        private ActionGameSample_SaveData _save;
        private ActionGameSample_Audio _audio;
        private ActionGameSample_Catalog _catalog;

        /// <summary> 開始が選ばれるのを待つタスク。 </summary>
        public SymphonyTask Started => _started.Task;

        /// <inheritdoc />
        public void Inject(
            ActionGameSample_SaveData save,
            ActionGameSample_Audio sound,
            ActionGameSample_Catalog catalog)
        {
            _save = save;
            _audio = sound;
            _catalog = catalog;
        }

        /// <summary> 画面を切り替える側が、このシーンのロード後に取得できるようにする。 </summary>
        private void OnEnable() => Partitura.Register(this, LifetimeEnum.Scene);

        /// <summary> 登録を外す。 </summary>
        private void OnDisable()
        {
            Partitura.Unregister(this);

            // 待っている側を残したままシーンが閉じた場合に、待ち続けさせない。
            _started.TrySetCanceled();
        }

        /// <summary> 決定キーで開始する。 </summary>
        private void Update()
        {
            bool isSubmitted = Keyboard.current is { } keyboard && keyboard.enterKey.wasPressedThisFrame
                || Gamepad.current is { } gamepad && gamepad.startButton.wasPressedThisFrame;

            if (isSubmitted) { _started.TrySetResult(); }
        }

        /// <summary> 記録、音量、開始ボタンを描く。 </summary>
        private void OnGUI()
        {
            if (_save == null) { return; }

            ActionGameSample_Gui.Begin();
            ActionGameSample_Gui.Label(new Rect(0f, 90f, 1280f, 100f), "Symphony Action", 72, TextAnchor.MiddleCenter);

            string bestTime = _save.BestSeconds > 0f ? $"{_save.BestSeconds:F1}秒" : "なし";
            ActionGameSample_Gui.Label(
                new Rect(0f, 210f, 1280f, 40f),
                $"最高記録    コイン {_save.BestCoins}枚    クリア時間 {bestTime}",
                26,
                TextAnchor.MiddleCenter);

            if (GUI.Button(new Rect(490f, 290f, 300f, 64f), "はじめる（Enter）")) { _started.TrySetResult(); }

            // OnGUIは1フレームに何度も呼ばれるため、変わったときだけ反映する。
            float bgmVolume = DrawVolume(390f, "BGM", _audio.BgmVolume);
            if (!Mathf.Approximately(bgmVolume, _audio.BgmVolume)) { _audio.BgmVolume = bgmVolume; }

            float seVolume = DrawVolume(430f, "効果音", _audio.SeVolume);
            if (!Mathf.Approximately(seVolume, _audio.SeVolume)) { _audio.SeVolume = seVolume; }

            if (GUI.Button(new Rect(800f, 428f, 90f, 28f), "試し聞き")) { _audio.PlaySe(_catalog.CoinSe); }

            ActionGameSample_Gui.Label(
                new Rect(0f, 520f, 1280f, 120f),
                "移動: A / D、矢印、左スティック    ジャンプ: Space、W、Aボタン    ポーズ: Esc、Start\n"
                + "敵は踏むと倒せます。針と穴に気を付けて、旗を目指してください。",
                22,
                TextAnchor.UpperCenter);
            ActionGameSample_Gui.End();
        }

        /// <summary> 音量の1行を描く。 </summary>
        /// <param name="y"> 描く高さ。 </param>
        /// <param name="label"> 名前。 </param>
        /// <param name="value"> 現在の音量。 </param>
        /// <returns> 操作後の音量。 </returns>
        private static float DrawVolume(float y, string label, float value)
        {
            ActionGameSample_Gui.Label(new Rect(420f, y - 4f, 100f, 32f), label, 20, TextAnchor.MiddleLeft);
            return GUI.HorizontalSlider(new Rect(530f, y + 6f, 250f, 24f), value, 0f, 1f);
        }
    }
}
