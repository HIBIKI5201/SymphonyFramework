using SymphonyFramework.AttaccaModule;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SymphonyFramework.Samples.AttaccaSample
{
    /// <summary> Attaccaによる追加ロード、優先度に基づくActive Scene切り替え、ロード完了待機、順序を選べるシーンの切り替えを実演する。 </summary>
    public sealed class AttaccaSample_Controller : MonoBehaviour
    {
        private const string SCENE_A = "AttaccaSample_SceneA";
        private const string SCENE_B = "AttaccaSample_SceneB";
        private const int PRIORITY_A = 5;
        private const int PRIORITY_B = 10;

        private static readonly CrossLoadOrderEnum[] ORDERS =
        {
            CrossLoadOrderEnum.LoadFirst,
            CrossLoadOrderEnum.UnloadFirst,
            CrossLoadOrderEnum.Parallel,
            CrossLoadOrderEnum.Overlap,
        };

        private readonly Queue<string> _commentaryLogs = new();
        private Vector2 _scrollPosition;
        private bool _isBusy;
        private float _sceneAProgress;
        private string _waitResult = "(not run)";
        private CrossLoadOrderEnum _order = CrossLoadOrderEnum.LoadFirst;

        /// <summary> ロード完了通知を登録し、実況ログを開始する。 </summary>
        private void Start()
        {
            AddCommentary("サンプルを開始しました。SceneA/SceneBはまだロードされていません。");
            AddCommentary("事前にSceneA/SceneBをBuild SettingsのScene Listへ追加してください。");

            Attacca.WhenLoaded(SCENE_A, () => AddCommentary($"{SCENE_A} のロード完了通知(RegisterAfterSceneLoad)を受信しました。"));
            Attacca.WhenLoaded(SCENE_B, () => AddCommentary($"{SCENE_B} のロード完了通知(RegisterAfterSceneLoad)を受信しました。"));
        }

        /// <summary> SceneAを優先度5で追加ロードする。 </summary>
        [ContextMenu("Load Scene A (priority 5)")]
        public async void LoadSceneA()
        {
            if (_isBusy)
            {
                return;
            }

            _isBusy = true;
            _sceneAProgress = 0f;
            AddCommentary($"{SCENE_A} を優先度{PRIORITY_A}で追加ロードします。");

            var request = new Movimento(SCENE_A, PRIORITY_A);
            IProgress<float> progress = new Progress<float>(
                value => _sceneAProgress = value);
            bool succeeded = await Attacca.LoadAsync(
                request,
                progress,
                mode: LoadSceneMode.Additive,
                token: destroyCancellationToken);

            AddCommentary(succeeded
                ? $"{SCENE_A} のロードに成功しました。"
                : $"{SCENE_A} のロードに失敗しました。Build SettingsにSceneが登録されているか確認してください。");
            _isBusy = false;
        }

        /// <summary> SceneBを優先度10で追加ロードする。優先度が現在のActive以上であればActiveも切り替わる。 </summary>
        [ContextMenu("Load Scene B (priority 10)")]
        public async void LoadSceneB()
        {
            if (_isBusy)
            {
                return;
            }

            _isBusy = true;
            AddCommentary($"{SCENE_B} を優先度{PRIORITY_B}で追加ロードします。優先度が現在のActive以上のため、ロード後にActiveへ切り替わります。");

            bool succeeded = await Attacca.LoadAsync(
                SCENE_B,
                mode: LoadSceneMode.Additive,
                priority: PRIORITY_B,
                token: destroyCancellationToken);

            AddCommentary(succeeded
                ? $"{SCENE_B} のロードに成功しました。"
                : $"{SCENE_B} のロードに失敗しました。Build SettingsにSceneが登録されているか確認してください。");
            _isBusy = false;
        }

        /// <summary> SceneAをアンロードする。 </summary>
        [ContextMenu("Unload Scene A")]
        public async void UnloadSceneA()
        {
            if (_isBusy)
            {
                return;
            }

            _isBusy = true;
            AddCommentary($"{SCENE_A} をアンロードします。Activeだった場合は次に優先度が高いシーンへ切り替わります。");
            await Attacca.UnloadAsync(SCENE_A, token: destroyCancellationToken);
            AddCommentary($"{SCENE_A} のアンロードが完了しました。");
            _isBusy = false;
        }

        /// <summary> SceneBをアンロードする。 </summary>
        [ContextMenu("Unload Scene B")]
        public async void UnloadSceneB()
        {
            if (_isBusy)
            {
                return;
            }

            _isBusy = true;
            AddCommentary($"{SCENE_B} をアンロードします。Activeだった場合は次に優先度が高いシーンへ切り替わります。");
            await Attacca.UnloadAsync(SCENE_B, token: destroyCancellationToken);
            AddCommentary($"{SCENE_B} のアンロードが完了しました。");
            _isBusy = false;
        }

        /// <summary> ロード済みのSceneAを明示的にActiveへ切り替える。 </summary>
        [ContextMenu("Set Active: Scene A")]
        public void SetActiveSceneA()
        {
            bool succeeded = Attacca.SetActiveScene(SCENE_A);
            AddCommentary(succeeded
                ? $"{SCENE_A} をActiveに切り替えました。"
                : $"{SCENE_A} は未ロードのため切り替えできません。");
        }

        /// <summary> ロード済みのSceneBを明示的にActiveへ切り替える。 </summary>
        [ContextMenu("Set Active: Scene B")]
        public void SetActiveSceneB()
        {
            bool succeeded = Attacca.SetActiveScene(SCENE_B);
            AddCommentary(succeeded
                ? $"{SCENE_B} をActiveに切り替えました。"
                : $"{SCENE_B} は未ロードのため切り替えできません。");
        }

        /// <summary> SceneAのロード完了をWaitForLoadSceneAsyncで待機する。 </summary>
        [ContextMenu("Wait For Scene A Load")]
        public async void WaitForSceneALoad()
        {
            _waitResult = "waiting...";
            AddCommentary($"{SCENE_A} のロード完了をWaitForLoadSceneAsyncで待機します。");

            try
            {
                await Attacca.WaitForLoadAsync(SCENE_A, destroyCancellationToken);
                _waitResult = "done";
                AddCommentary($"{SCENE_A} のロード完了を確認しました。");
            }
            catch (OperationCanceledException)
            {
                _waitResult = "(not run)";
            }
        }

        /// <summary> 選んだ順序で、ロード済みのシーンからもう片方へ切り替える。 </summary>
        [ContextMenu("Cross Load")]
        public async void CrossLoad()
        {
            if (_isBusy || !TryCreateStretto(out Stretto stretto)) { return; }

            await RunCrossLoadStep(
                $"{stretto.FromMovimento.SceneName} から {stretto.ToMovimento.SceneName} へ {stretto.Order} で切り替えます。",
                () => Attacca.CrossLoadAsync(stretto, token: destroyCancellationToken));
        }

        /// <summary> もう片方のシーンを用意し、合図を待つ状態で止める。 </summary>
        [ContextMenu("Prepare Cross Load")]
        public async void PrepareCrossLoad()
        {
            if (_isBusy || !TryCreateStretto(out Stretto stretto)) { return; }

            await RunCrossLoadStep(
                $"{stretto.ToMovimento.SceneName} を用意します。LoadFirstでは、Enterを押すまで映らず動きません。",
                () => Attacca.PrepareCrossLoadAsync(stretto, token: destroyCancellationToken));
        }

        /// <summary> 用意したシーンへ入れ替える。 </summary>
        [ContextMenu("Enter Cross Load")]
        public async void EnterCrossLoad()
        {
            if (_isBusy) { return; }

            await RunCrossLoadStep("用意したシーンへ入れ替えます。", Attacca.EnterCrossLoadAsync);
        }

        /// <summary> 前のシーンをアンロードして切り替えを終える。 </summary>
        [ContextMenu("Complete Cross Load")]
        public async void CompleteCrossLoad()
        {
            if (_isBusy) { return; }

            await RunCrossLoadStep("前のシーンをアンロードして、切り替えを終えます。", Attacca.CompleteCrossLoadAsync);
        }

        /// <summary> 切り替えを取り消し、前のシーンを続ける。 </summary>
        [ContextMenu("Cancel Cross Load")]
        public async void CancelCrossLoad()
        {
            if (_isBusy) { return; }

            await RunCrossLoadStep("切り替えを取り消し、前のシーンを続けます。", Attacca.CancelCrossLoadAsync);
        }

        /// <summary> ロード済みのシーンを前、もう片方を次にした切り替えの内容を作る。 </summary>
        /// <param name="stretto"> 作成した切り替えの内容。 </param>
        /// <returns> どちらかのシーンがロード済みで、作成できた場合はtrue。 </returns>
        private bool TryCreateStretto(out Stretto stretto)
        {
            Movimento sceneA = new(SCENE_A, PRIORITY_A);
            Movimento sceneB = new(SCENE_B, PRIORITY_B);
            if (Attacca.TryGetSceneInfo(SCENE_A, out _))
            {
                stretto = new Stretto(sceneA, sceneB, _order);
                return true;
            }

            if (Attacca.TryGetSceneInfo(SCENE_B, out _))
            {
                stretto = new Stretto(sceneB, sceneA, _order);
                return true;
            }

            AddCommentary("先にSceneAかSceneBをロードしてください。");
            stretto = default;
            return false;
        }

        /// <summary> 切り替えの操作を1つ実行し、結果を実況ログへ残す。 </summary>
        /// <param name="commentary"> 実行前に表示する説明。 </param>
        /// <param name="step"> 実行する操作。 </param>
        private async Awaitable RunCrossLoadStep(string commentary, Func<Awaitable<bool>> step)
        {
            _isBusy = true;
            AddCommentary(commentary);
            try
            {
                AddCommentary(await step() ? "成功しました。" : "失敗しました。Consoleのログを確認してください。");
            }
            catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
            {
                // 用意していない段階の操作と、段階を分けられない順序は例外で知らされる。
                AddCommentary(exception.Message);
            }
            catch (OperationCanceledException)
            {
                // サンプルのシーンを閉じた場合は、残す相手がいないため何もしない。
            }
            finally
            {
                _isBusy = false;
            }
        }

        /// <summary> シーン状態、操作ボタン、実況ログをIMGUIで描画する。 </summary>
        private void OnGUI()
        {
            float margin = Mathf.Max(12f, Screen.width * 0.025f);
            float width = Screen.width - (margin * 2f);
            float height = Screen.height - (margin * 2f);
            Rect outerRect = new(margin, margin, width, height);
            Rect innerRect = new(
                outerRect.x + 12f,
                outerRect.y + 28f,
                outerRect.width - 24f,
                outerRect.height - 40f);

            GUI.Box(outerRect, "Attacca Sample");

            GUILayout.BeginArea(innerRect);
            GUILayout.Label("実況解説");
            GUILayout.Label("1. Load Scene BはSceneAより優先度が高いため、両方ロード済みだとBがActiveになります。");
            GUILayout.Label("2. Active Sceneをアンロードすると、残りの中で最も優先度が高いシーンへ自動的に切り替わります。");
            GUILayout.Label("3. Wait For Scene A LoadはWaitForLoadSceneAsyncでロード完了だけを待ちます。");
            GUILayout.Label("4. Cross Loadは、ロード済みのシーンからもう片方へ、選んだ順序で切り替えます。");
            GUILayout.Space(8f);

            GUILayout.Label($"Active Scene : {SceneManager.GetActiveScene().name}");
            GUILayout.Label($"Wait Result  : {_waitResult}");
            GUILayout.Label($"Busy         : {_isBusy}");
            GUILayout.Label($"Scene A Progress : {_sceneAProgress:P0}");
            GUILayout.Space(8f);

            DrawSceneStatus(SCENE_A);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Load A")) { LoadSceneA(); }
            if (GUILayout.Button("Unload A")) { UnloadSceneA(); }
            if (GUILayout.Button("Set Active A")) { SetActiveSceneA(); }
            if (GUILayout.Button("Wait A")) { WaitForSceneALoad(); }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            DrawSceneStatus(SCENE_B);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Load B")) { LoadSceneB(); }
            if (GUILayout.Button("Unload B")) { UnloadSceneB(); }
            if (GUILayout.Button("Set Active B")) { SetActiveSceneB(); }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            DrawCrossLoad();

            GUILayout.Space(10f);
            GUILayout.Label("Commentary Log");
            float logHeight = Mathf.Max(160f, innerRect.height * 0.32f);
            _scrollPosition = GUILayout.BeginScrollView(_scrollPosition, GUILayout.Height(logHeight));
            GUILayout.TextArea(BuildCommentaryText(), GUILayout.ExpandHeight(true));
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        /// <summary> 切り替えの状態と操作ボタンを描画する。 </summary>
        private void DrawCrossLoad()
        {
            GUILayout.Label(Attacca.TryGetStrettoInfo(out StrettoInfo info)
                ? $"Cross Load | State: {info.State} | Order: {info.Order} | Progress: {info.Progress:P0}"
                : $"Cross Load | (none) | Next Order: {_order}");

            GUILayout.BeginHorizontal();
            foreach (CrossLoadOrderEnum order in ORDERS)
            {
                if (GUILayout.Toggle(_order == order, order.ToString(), GUI.skin.button)) { _order = order; }
            }

            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Cross Load")) { CrossLoad(); }
            if (GUILayout.Button("Prepare")) { PrepareCrossLoad(); }
            if (GUILayout.Button("Enter")) { EnterCrossLoad(); }
            if (GUILayout.Button("Complete")) { CompleteCrossLoad(); }
            if (GUILayout.Button("Cancel")) { CancelCrossLoad(); }
            GUILayout.EndHorizontal();
        }

        /// <summary> 指定シーンの公開状態スナップショットをラベル表示する。 </summary>
        /// <param name="sceneName"> 表示するScene名。 </param>
        private void DrawSceneStatus(string sceneName)
        {
            if (!Attacca.TryGetSceneInfo(sceneName, out LoadInfo sceneInfo))
            {
                GUILayout.Label($"{sceneName} | Untracked");
                return;
            }

            GUILayout.Label(
                $"{sceneInfo.SceneName} | State: {sceneInfo.State} | "
                + $"Priority: {sceneInfo.Priority} | Progress: {sceneInfo.Progress:P0} | "
                + $"Active: {sceneInfo.IsActive}");
        }

        /// <summary> 表示上限を維持しながら実況ログを末尾へ追加する。 </summary>
        private void AddCommentary(string message)
        {
            if (_commentaryLogs.Count >= 12)
            {
                _commentaryLogs.Dequeue();
            }

            _commentaryLogs.Enqueue(message);
        }

        /// <summary> 現在の実況ログを改行区切りの表示文字列へまとめる。 </summary>
        private string BuildCommentaryText()
        {
            StringBuilder builder = new();
            foreach (string log in _commentaryLogs)
            {
                builder.AppendLine(log);
            }

            return builder.ToString();
        }
    }
}
