# 2D アクションサンプル解説（ActionGameSample）

`ActionGameSample` は、**全 Runtime モジュールを 1 本の 2D アクションゲームに統合した公式スタートアップサンプル**です。タイトル→ステージ 1→ステージ 2→クリア／ゲームオーバー→記録保存までを、外部アセット不要（CC0 自作素材）で動かせます。

各モジュールの単体リファレンスを読む前に、このサンプルで「実ゲームでモジュール同士がどう噛み合うか」を掴むのが最短ルートです。

## 導入と最速起動手順

1. Unity で `Window > Package Manager` を開き、`Symphony Framework` を選択します。
2. `Samples` タブを開き、**`Action Game Sample`** の `Import` を押します。
3. **`Window > SymphonyFramework > Setup`** を開き、**全ての Runtime モジュールを ON** にして `適用して閉じる` を押します。
4. インポートされた `ActionGameSample.unity` を開いて **Play** します。
5. 初回は画面に「シーンが Build Settings に登録されていません」と表示されるので、**`登録して、Play Modeを終える`** ボタンを押し、もう一度 Play します。

![ActionGameSample のタイトル画面からステージ 1 プレイ・コイン取得までの動作 GIF](./Images/samples/action-gameplay.gif)

> [!NOTE]
> `AudioMixer` に `BGM` / `SE` グループが無い環境でも、`ActionGameSample_Audio` が自動で通常の `AudioSource` へフォールバックして音を鳴らします。設定なしのまま最後まで遊べます。

### 操作方法

| 操作 | キーボード | ゲームパッド |
| --- | --- | --- |
| 左右移動 | `A` / `D`、左右矢印 | 左スティック / 十字キー |
| ジャンプ（押す長さで高さ調整） | `Space`、`W`、上矢印 | A ボタン（`buttonSouth`） |
| タイトル開始 | `Enter` / ボタンクリック | `Start` |
| ポーズ / 再開 | `Esc` | `Start` |

## 5 シーン構成と Additive / Suite の動き

サンプルは「常駐する入口シーン 1 つ＋切り替える画面・ステージ 4 つ」の **5 シーン構成** です。

```mermaid
flowchart TB
  Root["ActionGameSample.unity (常駐・Controller とカメラ)"]
  Title["ActionGameSample_Title.unity (Attacca 単体ロード)"]
  Hud["ActionGameSample_Hud.unity (priority: 0 / 両ステージで共有)"]
  S1["ActionGameSample_Stage1.unity (priority: 10)"]
  S2["ActionGameSample_Stage2.unity (priority: 10)"]

  Root -->|"ShowTitleAsync"| Title
  Root -->|"EnterStageAsync (Stage1Asset)"| S1Suite["Suite: ActionGame_Stage1"]
  Root -->|"EnterStageAsync (Stage2Asset)"| S2Suite["Suite: ActionGame_Stage2"]

  subgraph S1Suite["ActionGameSample_Stage1Asset"]
    Hud -->|"Depends On"| S1
  end
  subgraph S2Suite["ActionGameSample_Stage2Asset"]
    Hud -->|"Depends On"| S2
  end
```

`ActionGameSample_Stage1Asset`（`SuiteName: ActionGame_Stage1`）と `ActionGameSample_Stage2Asset`（`SuiteName: ActionGame_Stage2`）は、どちらも共通の `ActionGameSample_Hud` に依存しています。

![ステージ 1 プレイ中の Hierarchy（ActionGameSample / ActionGameSample_Hud / Active Scene の ActionGameSample_Stage1）](./Images/samples/action-hierarchy.png)

```text
ActionGameSample_Stage1Asset:
├─ ActionGameSample_Hud     Priority: 0   Depends On: []
└─ ActionGameSample_Stage1  Priority: 10  Depends On: [ActionGameSample_Hud]

ActionGameSample_Stage2Asset:
├─ ActionGameSample_Hud     Priority: 0   Depends On: []
└─ ActionGameSample_Stage2  Priority: 10  Depends On: [ActionGameSample_Hud]
```

> [!TIP]
> **ここが設計の見どころです。** ステージ 1 → ステージ 2 へ切り替えるとき、先に次の `SuiteAsset` をロードしてから前の `SuiteAsset` をアンロードしています。こうすることで `ActionGameSample_Hud` の保持カウントが 0 にならず、**HUD シーンを閉じずにステージだけを差し替えられます。**

## 主要スクリプトの役割とモジュール対応表

| スクリプト | 主な役割 | 使用モジュール・API |
| --- | --- | --- |
| `ActionGameSample_Controller` | 入口シーンで「準備→タイトル→ゲーム→結果」を 1 本の `async` メソッドで回す | `Attacca`, `Suite`, `Partitura`, `Manuscript`, `Fermata`, `Debug`（`HUD` / `StopWatch` / `Logger`）, `Utility`（`SymphonyTask` / `Tween`） |
| `ActionGameSample_Session` | 残機・コイン・時間・最高記録更新を管理する Unity 非依存のピュア C# クラス | `Utility`（`SymphonyTaskCompletionSource`）, `Partitura.CreateInstance` |
| `ActionGameSample_Stage` | 1 ステージの地形を 12 列/フレームで分割生成し、当たり判定とコイン演出を担当 | `Attacca`（`IInitializeAsync`）, `Partitura`（`IInjectable`）, `Fermata`, `Utility`（`Tween.PausableTweening`） |
| `ActionGameSample_Title` | 最高記録・BGM/SE 音量スライダー・開始ボタンを描画し、開始待機タスクを公開 | `Partitura`（`IInjectable`・`OnEnable`/`OnDisable` 登録解除）, `Utility`（`SymphonyTaskCompletionSource`） |
| `ActionGameSample_Hud` | ステージ番号・残機・コイン・残り時間を画面上部へ描画 | `Partitura`（`IInjectable<ActionGameSample_Session>`） |
| `ActionGameSample_PauseCategory` | ゲームプレイ専用の空 interface `IActionGameSample_Gameplay : IPausable` を定義 | `Fermata` |
| `ActionGameSample_Player` | 移動・可変ジャンプ・コヨーテタイム・踏みつけ判定。ポーズ中は停止 | `Fermata`（`IActionGameSample_Gameplay`） |
| `ActionGameSample_Enemy` | 壁と足場の端で折り返す敵。ポーズ中は停止 | `Fermata`（`IActionGameSample_Gameplay`） |
| `ActionGameSample_SaveData` | `BestCoins`・`BestSeconds`・`BgmVolume`・`SeVolume` を保持する `Content` | `Manuscript` |
| `ActionGameSample_Audio` | `BGM` / `SE` グループの取得・音量変更（Mixer 不在時は通常 `AudioSource` へフォールバック） | `Sonority` |
| `ActionGameSample_Catalog` | 全スプライト・AudioClip の参照をまとめる `ScriptableObject` | —（`Partitura` で共有） |
| `ActionGameSample_TileMap` | テキスト定義のマップを保持し、移動・衝突を解決する純 C# クラス | — |
| `ActionGameSample_Gui` | 1280×720 基準の `OnGUI` スケーリング・暗転カバー描画補助 | — |

## コードで追う設計パターン

### 1. 準備〜コンストラクタ注入〜ループ進行（`ActionGameSample_Controller.RunAsync`）

```csharp
private async SymphonyTask RunAsync(CancellationToken token)
{
    _save = await Manuscript.LoadAsync<ActionGameSample_SaveData>(token);
    Partitura.Register(_save, LifetimeEnum.Scene);
    Partitura.Register(_catalog, LifetimeEnum.Scene);

    // コンストラクタの引数（ActionGameSample_SaveData）は Partitura から自動解決される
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
```

### 2. HUD を落とさないステージ切替（`EnterStageAsync`）

```csharp
private async SymphonyTask EnterStageAsync(SuiteAsset stage, CancellationToken token)
{
    await FadeAsync(1f, token);
    StopWatch.Start(LOAD_STOPWATCH, $"{stage.SuiteName} のロード");

    // 次を先にロードしてから前をアンロードすると、共有している HUD シーンが閉じずに残る。
    await Attacca.LoadAsync(stage, token: token);
    if (_currentStage != null) { await Attacca.UnloadAsync(_currentStage, token: token); }

    _currentStage = stage;
    StopWatch.Stop(LOAD_STOPWATCH);
}
```

### 3. 地形が揃うまで暗転解除しない（`ActionGameSample_Stage`）

シーンのルート GameObject に `IInjectable` と `IInitializeAsync` を実装しておくと、`Attacca.LoadAsync` が依存注入と非同期初期化の完了まで待機します。

```csharp
public void Inject(
    ActionGameSample_Session session,
    ActionGameSample_Audio sound,
    ActionGameSample_Catalog catalog)
{
    _session = session;
    _audio = sound;
    _catalog = catalog;
}

async Task IInitializeAsync.InitializeAsync()
{
    _map = new ActionGameSample_TileMap(_layout);
    await BuildTilesAsync(destroyCancellationToken); // 12 列/フレームずつ分割生成
    BuildActors();
    _session.AttemptStarted += Restart;
}
```

### 4. ポーズ画面と暗転は止めず、ゲームプレイだけ止める（`Fermata`）

```csharp
// ActionGameSample_PauseCategory.cs
public interface IActionGameSample_Gameplay : IPausable { }

// プレイヤーや敵は OnEnable / OnDisable で登録解除し、Pause/Resume でフラグを更新。
// コイン取得演出もポーズ連動 Tween を使うため、ポーズ中は空中でピタッと止まります。
await Tween.PausableTweening<float, IActionGameSample_Gameplay>(
    0f,
    ratio =>
    {
        coin.transform.position = origin + Vector2.up * (ratio * COIN_POP_HEIGHT);
        coin.color = new Color(1f, 1f, 1f, Mathf.Min(0.99f, 1f - ratio));
    },
    1f,
    COIN_POP_SECONDS,
    token: destroyCancellationToken);
```

### 5. セーブデータ読み込みと並列保存（`Manuscript` × `SymphonyTask`）

リザルトでは「保存が終わるまで待たせない」「表示が先に終わっても保存を打ち切らない」を `SymphonyTask.WhenAll` で 1 行にまとめています。

```csharp
await SymphonyTask.WhenAll(
    SaveAsync(token),
    ShowMessageAsync(isRecord ? $"{headline}\n記録を更新しました" : headline, token));
```

## 自分のゲームに流用するコツ

1. **常駐入口シーンに `Controller` を置き、1 本の `async` で進行を書く**: タイトル→ステージ→リザルトの遷移条件が 1 ファイルに集まるため、フローの見通しが劇的に良くなります。
2. **進行状態（`Session`）をピュア C# に切り出す**: `UnityEngine` に依存させず `Partitura.CreateInstance<T>()` で組み立てることで、UI・ステージ・テストが互いに疎結合につながります。
3. **ポーズカテゴリーを用途別に分ける**: `Time.timeScale = 0` に頼らず `IActionGameSample_Gameplay : IPausable` のような空 interface を使うと、ポーズ UI や暗転フェード・BGM を動かしたまま安全に止められます。

## その他の単機能サンプル一覧

特定モジュールだけを最小構成で試したいときは、Package Manager の `Samples` タブから以下を個別にインポートしてください。

| サンプル | 確認できる内容 | 実行前の追加設定 |
| --- | --- | --- |
| `PartituraSample` | 登録、同期取得、非同期取得、Persistent 登録 | Setup で `Partitura` を ON |
| `ManuscriptSample` | 複数データ型の編集、保存、再ロード、削除 | Setup で `Manuscript` を ON |
| `AttaccaSample` | 追加ロード、Active Scene 切替、順序付き切替、アンロード | 対象シーンを Build Settings へ追加 |
| `SuiteSample` | 依存順ロード、ブロック切替時の共有シーン保持、単体ロード共存 | 対象シーンを Build Settings へ追加 |
| `FermataSample` | カテゴリーごとのポーズ切替、`IPausable`、ポーズ対応待機 | Setup で `Fermata` を ON |
| `SonoritySample` | `AudioSource` 取得、キー再生、音量制御 | `AudioMixer` と `AudioConfig.asset` を設定 |
| `DebuggerSample` | `Logger`、`HUD`、`StopWatch` | Setup で `Debug HUD` を ON |
