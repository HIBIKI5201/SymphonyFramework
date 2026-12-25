using System;
using System.Linq;
using System.Threading;

using SymphonyFramework.AttaccaModule;
using SymphonyFramework.Debugger;
using SymphonyFramework.Exceptions;
using SymphonyFramework.FermataModule;
using SymphonyFramework.ManuscriptModule;
using SymphonyFramework.PartituraModule;
using SymphonyFramework.SuiteModule;
using SymphonyFramework.Utility;

using UnityEngine;
using UnityEngine.InputSystem;

namespace SymphonyFramework.Samples.ActionGameSample
{
    /// <summary>
    ///     タイトル、ステージ、結果の流れを1つのasyncメソッドで進める、サンプルの入口。
    /// </summary>
    /// <remarks>
    ///     入口のシーンにはこれとカメラだけを置き、タイトルはAttacca、ステージはSuiteでロードする。
    /// </remarks>
    public sealed class ActionGameSample_Controller : MonoBehaviour
    {
        private const string TITLE_SCENE = "ActionGameSample_Title";
        private const string LOAD_STOPWATCH = "ActionGameSample.LoadStage";
        private const float FADE_SECONDS = 0.35f;
        private const float MESSAGE_SECONDS = 1.6f;

        [SerializeField, Tooltip("画像と音。")]
        private ActionGameSample_Catalog _catalog;

        [SerializeField, Tooltip("遊ぶ順に並べたステージ。どれもHUDのシーンを共有する。")]
        private SuiteAsset[] _stages;

        [SerializeField, Tooltip("1ステージの制限時間（秒）。")]
        private float _limitSeconds = 90f;

        private ActionGameSample_SaveData _save;
        private ActionGameSample_Session _session;
        private ActionGameSample_Audio _audio;
        private SuiteAsset _currentStage;
        private string _message;
        private string _setupProblem;
        private float _cover = 1f;
        private Color _titleSkyColor;

        /// <summary> 全体の流れを始める。途中の失敗は画面とConsoleの両方へ出す。 </summary>
        private async void Start()
        {
            try
            {
                if (TryFindMissingScene(out string sceneName))
                {
                    _setupProblem = $"シーン「{sceneName}」がBuild Settingsに登録されていません。";
                    return;
                }

                await RunAsync(destroyCancellationToken);
            }
            catch (OperationCanceledException)
            {
                // Play Modeの終了とシーンの破棄では、途中で止まるのが正しい。
            }
            catch (NotInitializedException exception)
            {
                _setupProblem = "このサンプルは全てのモジュールを使います。"
                    + "Window > SymphonyFramework > Setup で有効にしてください。";
                SymphonyFramework.Debugger.Logger.LogException(exception, this);
            }
            catch (Exception exception)
            {
                _setupProblem = "サンプルが止まりました。Consoleを確認してください。";
                SymphonyFramework.Debugger.Logger.LogException(exception, this);
            }
        }

        /// <summary> ポーズを切り替える。 </summary>
        private void Update()
        {
            bool isPausePressed = Keyboard.current is { } keyboard && keyboard.escapeKey.wasPressedThisFrame
                || Gamepad.current is { } gamepad && gamepad.startButton.wasPressedThisFrame;

            if (isPausePressed && _session is { IsPlaying: true })
            {
                SetPaused(!Fermata.IsPaused<IActionGameSample_Gameplay>());
            }
        }

        /// <summary> 登録したものを外し、シーンをまたいで残るものを元へ戻す。 </summary>
        private void OnDestroy()
        {
            HUD.RemoveText(GetDebugText);
            _audio?.StopBgm();

            Partitura.Unregister(_catalog);
            if (_save != null) { Partitura.Unregister(_save); }

            if (_audio != null) { Partitura.Unregister(_audio); }

            if (_session != null)
            {
                Partitura.Unregister(_session);

                try { SetPaused(false); }
                catch (NotInitializedException)
                {
                    // Play Modeの終了では先にFrameworkが終わる。ポーズの状態も一緒に消えている。
                }
            }
        }

        /// <summary> 準備をし、タイトルとゲームを繰り返す。 </summary>
        /// <param name="token"> このオブジェクトの破棄で止めるトークン。 </param>
        private async SymphonyTask RunAsync(CancellationToken token)
        {
            _save = await Manuscript.LoadAsync<ActionGameSample_SaveData>(token);
            Partitura.Register(_save, LifetimeEnum.Scene);
            Partitura.Register(_catalog, LifetimeEnum.Scene);

            // コンストラクタの引数は、登録済みのものから渡される。
            _session = Partitura.CreateInstance<ActionGameSample_Session>();
            Partitura.Register(_session, LifetimeEnum.Scene);

            _audio = new ActionGameSample_Audio(_save, gameObject);
            Partitura.Register(_audio, LifetimeEnum.Scene);
            _audio.PlayBgm(_catalog.Bgm);

            HUD.AddText(GetDebugText);
            _titleSkyColor = Camera.main.backgroundColor;

            while (true)
            {
                await ShowTitleAsync(token);
                await PlayGameAsync(token);
            }
        }

        /// <summary> タイトルを開き、開始が選ばれるまで待つ。 </summary>
        /// <param name="token"> 中断用のトークン。 </param>
        private async SymphonyTask ShowTitleAsync(CancellationToken token)
        {
            // ステージが変えた背景色を戻す。
            Camera.main.backgroundColor = _titleSkyColor;

            await Attacca.LoadAsync(TITLE_SCENE, token: token);
            await FadeAsync(0f, token);

            await Partitura.Get<ActionGameSample_Title>().Started;

            // 音量はタイトルでだけ変えられるため、ここで保存する。
            await Manuscript.SaveAsync<ActionGameSample_SaveData>(token);
            await FadeAsync(1f, token);
            await Attacca.UnloadAsync(TITLE_SCENE, token: token);
        }

        /// <summary> 最初のステージから、クリア、残機切れ、中断のどれかまで進める。 </summary>
        /// <param name="token"> 中断用のトークン。 </param>
        private async SymphonyTask PlayGameAsync(CancellationToken token)
        {
            _session.Begin();
            ActionGameSample_ResultEnum result = ActionGameSample_ResultEnum.Cleared;

            foreach (SuiteAsset stage in _stages)
            {
                _session.EnterNextStage();
                await EnterStageAsync(stage, token);
                result = await PlayStageAsync(token);
                if (result != ActionGameSample_ResultEnum.Cleared) { break; }
            }

            bool isRecord = _session.TryUpdateRecord(result == ActionGameSample_ResultEnum.Cleared);
            string headline = result switch
            {
                ActionGameSample_ResultEnum.Cleared => $"全ステージクリア    {_session.Seconds:F1}秒",
                ActionGameSample_ResultEnum.Missed => "ゲームオーバー",
                _ => "タイトルへ戻ります",
            };

            // 保存が長引いても表示を待たせず、表示が先に終わっても保存を打ち切らない。
            await SymphonyTask.WhenAll(
                SaveAsync(token),
                ShowMessageAsync(isRecord ? $"{headline}\n記録を更新しました" : headline, token));

            await FadeAsync(1f, token);
            await Attacca.UnloadAsync(_currentStage, token: token);
            _currentStage = null;
        }

        /// <summary> ステージを切り替える。 </summary>
        /// <param name="stage"> 次のステージ。 </param>
        /// <param name="token"> 中断用のトークン。 </param>
        private async SymphonyTask EnterStageAsync(SuiteAsset stage, CancellationToken token)
        {
            await FadeAsync(1f, token);
            StopWatch.Start(LOAD_STOPWATCH, $"{stage.SuiteName} のロード");

            // 次を先にロードしてから前をアンロードすると、共有しているHUDのシーンが閉じずに残る。
            await Attacca.LoadAsync(stage, token: token);
            if (_currentStage != null) { await Attacca.UnloadAsync(_currentStage, token: token); }

            _currentStage = stage;
            StopWatch.Stop(LOAD_STOPWATCH);
        }

        /// <summary> クリアするか、残機が無くなるか、中断するまで挑戦を繰り返す。 </summary>
        /// <param name="token"> 中断用のトークン。 </param>
        /// <returns> 最後の挑戦の終わり方。 </returns>
        private async SymphonyTask<ActionGameSample_ResultEnum> PlayStageAsync(CancellationToken token)
        {
            while (true)
            {
                SymphonyTask<ActionGameSample_ResultEnum> attempt = _session.PlayAttemptAsync(_limitSeconds);
                FadeAsync(0f, token).Forget();

                ActionGameSample_ResultEnum result = await attempt;
                token.ThrowIfCancellationRequested();
                SetPaused(false);

                bool isFinished = result != ActionGameSample_ResultEnum.Missed || _session.Lives <= 0;
                if (isFinished) { return result; }

                await ShowMessageAsync($"ミス！  残機 {_session.Lives}", token);
                await FadeAsync(1f, token);
            }
        }

        /// <summary> 記録を保存する。 </summary>
        /// <param name="token"> 中断用のトークン。 </param>
        private static async SymphonyTask SaveAsync(CancellationToken token) =>
            await Manuscript.SaveAsync<ActionGameSample_SaveData>(token);

        /// <summary> 画面の中央に文を出し、少し待つ。 </summary>
        /// <param name="message"> 出す文。 </param>
        /// <param name="token"> 中断用のトークン。 </param>
        private async SymphonyTask ShowMessageAsync(string message, CancellationToken token)
        {
            _message = message;
            await UnityEngine.Awaitable.WaitForSecondsAsync(MESSAGE_SECONDS, token);
            _message = null;
        }

        /// <summary> 画面の黒さを滑らかに変える。 </summary>
        /// <param name="target"> 変えた後の黒さ（0から1）。 </param>
        /// <param name="token"> 中断用のトークン。 </param>
        private async SymphonyTask FadeAsync(float target, CancellationToken token)
        {
            if (Mathf.Approximately(_cover, target)) { return; }

            await Tween.Tweening(_cover, value => _cover = value, target, FADE_SECONDS, token: token);
            _cover = target;
        }

        /// <summary> ゲームプレイだけを止める、または再開する。 </summary>
        /// <param name="isPaused"> 止めるならtrue。 </param>
        private static void SetPaused(bool isPaused) => Fermata.SetPause<IActionGameSample_Gameplay>(isPaused);

        /// <summary> Debug HUDに出す状態。 </summary>
        /// <returns> 表示する文。 </returns>
        private string GetDebugText() =>
            $"Action Game: {(_currentStage == null ? "Title" : _currentStage.SuiteName)}"
            + $" / 保持中のシーン {string.Join(", ", Attacca.GetSuiteInfos().SelectMany(info => info.HeldSceneNames).Distinct())}";

        /// <summary> メッセージ、ポーズ画面、暗転、設定の案内を描く。 </summary>
        private void OnGUI()
        {
            // 他のシーンが描くHUDとタイトルも覆えるよう、最後に描く。
            GUI.depth = -100;
            ActionGameSample_Gui.Cover(_cover);
            ActionGameSample_Gui.Begin();

            if (_setupProblem != null) { DrawSetupProblem(); }
            else if (_message != null)
            {
                ActionGameSample_Gui.Label(new Rect(0f, 260f, 1280f, 160f), _message, 48, TextAnchor.MiddleCenter);
            }
            else if (_session is { IsPlaying: true } && Fermata.IsPaused<IActionGameSample_Gameplay>())
            {
                DrawPauseMenu();
            }

            ActionGameSample_Gui.End();
        }

        /// <summary> ポーズ画面を描く。 </summary>
        private void DrawPauseMenu()
        {
            ActionGameSample_Gui.Label(new Rect(0f, 200f, 1280f, 80f), "ポーズ中", 48, TextAnchor.MiddleCenter);

            if (GUI.Button(new Rect(490f, 310f, 300f, 56f), "再開（Esc）")) { SetPaused(false); }

            if (GUI.Button(new Rect(490f, 380f, 300f, 56f), "タイトルへ戻る"))
            {
                _session.TryFinishAttempt(ActionGameSample_ResultEnum.Quit);
            }
        }

        /// <summary> 動かすために足りない設定を案内する。 </summary>
        private void DrawSetupProblem()
        {
            ActionGameSample_Gui.Label(new Rect(140f, 220f, 1000f, 160f), _setupProblem, 28, TextAnchor.MiddleCenter);

#if UNITY_EDITOR
            if (TryFindMissingScene(out _)
                && GUI.Button(new Rect(440f, 400f, 400f, 56f), "登録して、Play Modeを終える"))
            {
                RegisterScenes();
                UnityEditor.EditorApplication.isPlaying = false;
            }
#endif
        }

        /// <summary> ロードするシーンのうち、Build Settingsに無いものを探す。 </summary>
        /// <param name="sceneName"> 最初に見つかったシーン名。無ければnull。 </param>
        /// <returns> 見つかったならtrue。 </returns>
        private bool TryFindMissingScene(out string sceneName)
        {
            sceneName = _stages
                .SelectMany(stage => stage.Entries.Select(entry => entry.SceneName))
                .Prepend(TITLE_SCENE)
                .FirstOrDefault(name => !Application.CanStreamedLevelBeLoaded(name));
            return sceneName != null;
        }

#if UNITY_EDITOR
        /// <summary> このサンプルのフォルダにあるシーンを、Build Settingsの末尾へ足す。 </summary>
        private void RegisterScenes()
        {
            string folder = System.IO.Path.GetDirectoryName(gameObject.scene.path);
            var registered = UnityEditor.EditorBuildSettings.scenes.ToList();

            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:Scene", new[] { folder }))
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                if (registered.Exists(scene => scene.path == path)) { continue; }

                registered.Add(new UnityEditor.EditorBuildSettingsScene(path, enabled: true));
            }

            UnityEditor.EditorBuildSettings.scenes = registered.ToArray();
        }
#endif
    }
}
