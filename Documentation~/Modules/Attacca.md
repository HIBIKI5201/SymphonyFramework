# Attacca

シーンを 1 つずつ、名前を並べて、または依存関係を持つ組（[Suite](./Suite.md)）として非同期でロード・アンロードします。名前はイタリア語で「切れ目なく次へ」。1 つのシーンは `Movimento`（楽章）、シーンの組は `Suite`（組曲）、切り替え方は `Stretto`（前の主題が終わる前に次の声部が入る手法）で表します。

## 解決する課題と Before / After

Unity 標準の `SceneManager.LoadScene` だけでは、**読み込み進捗の通知・依存注入・非同期初期化の完了待ち・Active Scene 優先度制御・失敗時の巻き戻し**を毎回自前で書く必要があります。`Attacca` はこれらを 1 つの入口に統合し、「ロード完了＝すぐ使える状態」を保証します。

:::tabs
:::tab After（Attacca）
```csharp
using System;
using SymphonyFramework.AttaccaModule;
using UnityEngine;
using UnityEngine.SceneManagement;

public async void OpenGameScene()
{
    Movimento movimento = new("Game", priority: 10);
    IProgress<float> progress = new Progress<float>(v => Debug.Log($"Loading: {v:P0}"));

    // 依存注入と IInitializeAsync の完了まで待機してから true が返る
    bool ok = await Attacca.LoadAsync(movimento, progress, LoadSceneMode.Additive, destroyCancellationToken);
    if (ok) { Attacca.SetActiveScene("Game"); }
}
```
:::tab Before（素の SceneManager）
```csharp
using UnityEngine;
using UnityEngine.SceneManagement;

public async void OpenGameSceneLegacy()
{
    var op = SceneManager.LoadSceneAsync("Game", LoadSceneMode.Additive);
    while (!op.isDone)
    {
        Debug.Log($"Loading: {op.progress:P0}");
        await Awaitable.NextFrameAsync();
    }
    // Active Scene の競合判定、サービス受け渡し、初期化待ちは全部自前で実装が必要
    SceneManager.SetActiveScene(SceneManager.GetSceneByName("Game"));
}
```
:::

- **すること**: シーン名・`Movimento`・`SuiteAsset` のロード／アンロード、順序選択可能な切替（`Stretto` / `CrossLoadAsync`）、進捗通知、優先度による Active Scene 選択、`IInjectable` 自動注入と `IInitializeAsync` 待機、Play 開始時の初期シーン処理
- **しないこと**: Build Settings へのシーン登録、ロード画面やフェード UI の描画

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | `SymphonyFramework.AttaccaModule`（`SuiteAsset` など Suite の型は `SymphonyFramework.SuiteModule`） |
| 主な公開型 | `Attacca` / `Movimento` / `Stretto` / `StrettoInfo` / `CrossLoadOrderEnum` / `StrettoStateEnum` / `LoadInfo` / `LoadStateEnum` / `IInitializeAsync` / `InitializationException` / `SuiteAsset` / `SuiteInfo` |
| メニューパス | `Window > SymphonyFramework > Symphony Administrator` の `Attacca` パネル |
| 設定の保存先 | `Assets/Settings/SymphonyFramework/SceneLoadConfig.asset`（7.5 以前から使うプロジェクトでは `Assets/Resources/SymphonyFramework/`） |

## クイックスタート

対象シーンを Build Settings へ追加し、`Movimento` を渡して `LoadAsync` を呼びます。

```csharp
using System;
using SymphonyFramework.AttaccaModule;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class SceneStarter : MonoBehaviour
{
    public async void LoadGameAsync()
    {
        Movimento request = new("Game", priority: 10);
        IProgress<float> progress = new Progress<float>(
            value => Debug.Log($"Loading: {value:P0}"));

        bool succeeded = await Attacca.LoadAsync(
            request,
            progress,
            mode: LoadSceneMode.Additive,
            token: destroyCancellationToken);

        if (succeeded)
        {
            Attacca.SetActiveScene("Game");
        }
    }
}
```

> [!TIP]
> シーン名を文字列で書かずに [AutoEnumGenerator](./AutoEnumGenerator.md) の `nameof(SceneListEnum.Game)` を使うと、タイポをコンパイル時に防げます。

![Additive ロード中の Hierarchy（Active Scene が太字の ActionGameSample_Stage1 に切り替わった状態）](../Images/samples/action-hierarchy.png)

## 仕組みとフロー

### 単体ロードから完了までのライフサイクル

```mermaid
flowchart LR
  Call["Attacca.LoadAsync(Movimento)"] --> Load["Additive で非同期ロード"]
  Load --> Inject["ルートへ IInjectable 自動注入 (Partitura)"]
  Inject --> Init["IInitializeAsync.InitializeAsync() を待機"]
  Init --> Active["優先度比較で Active Scene を決定"]
  Active --> Done["true を返す / WhenLoaded 通知"]
  Inject -.->|"失敗時"| Rollback["シーンを片付け InitializationException"]
  Init -.->|"失敗時"| Rollback
```

1. **シーンはいつも Additive でロードします。** `LoadSceneMode.Single` を指定すると、対象を眠らせてロードし、他の追跡シーンを眠らせてから対象を起こします。初期化が終わったところで他の追跡シーンをアンロードします（Suite 保持シーンは残します）。
2. **Active Scene は優先度で決まります。** ロードしたシーンの優先度が今の Active Scene 以上なら、初期化後に Active にします（`Single` のみ消えるシーンへの生成を防ぐため初期化前に Active にします）。`Movimento` はシーン名と優先度を 1 つの値として持ちます。
3. **ロードは初期化が終わるまで完了しません。** ルート GameObject の `IInjectable<T...>` へ [Partitura](./Partitura.md) から依存を注入し、`IInitializeAsync` 完了を待ってから `true` を返します。それまで状態は `Loading` のままです。
4. **[Suite](./Suite.md) が保持しているシーンは、シーン名指定ではアンロードしません。** 警告を出して `false` を返します。`Attacca.UnloadAsync(SuiteAsset)` で片付けます。
5. **同じシーンへの要求は 1 つにまとめます。** ロード中にもう一度ロードすると同じ完了を待ちます。キャンセルは呼び出し側の待機だけを終え、待つ側が 0 人になったロードは終了後に自動片付けします。
6. **状態はスナップショットです。** `GetSceneInfos` / `TryGetSceneInfo` が返す `LoadInfo` は取得時点の値から変わりません。

## 使い分け

| 状況 | 使う手段 | 理由 |
| --- | --- | --- |
| 1 シーン・独立した複数シーンを追加でロードする | `Attacca.LoadAsync` | 優先度による Active 選択・依存注入・初期化待機を 1 本で行える |
| 前のシーンを次のシーンへ切り替える | `Attacca.CrossLoadAsync` | 順序を選べ、失敗時の後始末まで行う |
| シーン間の依存順序や共有保持を管理したい | `Attacca.LoadAsync(SuiteAsset)`（[Suite](./Suite.md)） | `Depends On` で段階ロードし、参照カウントで共有シーンを保護できる |
| `SceneManager.LoadScene` の既存コードと混在する | `Attacca.RegisterLoadedScene` | 既存ロード済みシーンを Attacca の優先度管理へ組み込める |

## 実践レシピ

### シーンを切り替える

`CrossLoadAsync` へ前後のシーンを渡します。順序を省くと `LoadFirst` になり、次のシーンの用意ができるまで前のシーンが動き続けます。

```mermaid
flowchart LR
  subgraph LF["LoadFirst (既定)"]
    direction LR
    LF1["次を眠らせてロード"] --> LF2["前を眠らせ、次を起こす"] --> LF3["前をアンロード"]
  end
  subgraph UF["UnloadFirst"]
    direction LR
    UF1["前をアンロード"] --> UF2["次をロード"]
  end
  subgraph OV["Overlap"]
    direction LR
    OV1["次を動く状態でロード"] --> OV2["前をアンロード"]
  end
```

```csharp
using SymphonyFramework.AttaccaModule;
using UnityEngine;

public sealed class StageSwitcher : MonoBehaviour
{
    public async void GoToNextStage()
    {
        // 失敗した場合は Stage1 がそのまま続く。
        bool succeeded = await Attacca.CrossLoadAsync("Stage1", "Stage2");
    }

    public async void GoToLargeStage()
    {
        // 2 つを同時にメモリへ載せない。途中は何も映らないため、先に画面を隠しておく。
        Stretto stretto = new(
            new Movimento("Stage1"),
            new Movimento("LargeStage", priority: 10),
            CrossLoadOrderEnum.UnloadFirst);

        // 先に消す順序では戻る先が無いため、失敗したときの行き先を用意する。
        if (!await Attacca.CrossLoadAsync(stretto)) { await Attacca.LoadAsync("Title"); }
    }
}
```

| 順序 | 流れ | 途中の画面 | 次のシーンのロード失敗時 |
| --- | --- | --- | --- |
| `LoadFirst`（既定） | 次を眠らせてロード → 前を眠らせ、次を起こす → 前をアンロード | 前のシーン | 前のシーンがそのまま続く |
| `UnloadFirst` | 前をアンロード → 次をロード | 何も映らない | 前後どちらも残らない |
| `Parallel` | 前を眠らせる → 前のアンロードと次のロードを同時開始 | 何も映らない | 前後どちらも残らない |
| `Overlap` | 次を動く状態でロード → 前をアンロード | 前後の両方 | 前のシーンがそのまま続く |

> [!NOTE]
> 「眠らせる」は、シーンのルート GameObject を非アクティブにすることです。眠らせてロードしたシーンでは `Awake` と `OnEnable` が 1 回走り、続けて `OnDisable` が走ります。`Start` は起こすまで走りません。

`SuiteAsset` も前後のどちらにでも渡せます。前後の両方にあるシーンはどの順序でも落とさず、眠らせません（[Suite](./Suite.md#suiteを切り替える)）。

### 裏で用意し、合図で切り替える

切り替えを「用意」「入れ替え」「完了」に分けると、その間に暗転や演出を挟めます。使える順序は `LoadFirst` と `Overlap` です。

```csharp
using SymphonyFramework.AttaccaModule;
using UnityEngine;

public sealed class TitleMenu : MonoBehaviour
{
    [SerializeField] private CanvasGroup _curtain;
    private bool _isReady;

    private async void Start()
    {
        Stretto stretto = new(new Movimento("Title"), new Movimento("Game"));
        _isReady = await Attacca.PrepareCrossLoadAsync(stretto);
    }

    public async void OnStartButton()
    {
        if (!_isReady) { return; }

        _isReady = false;
        _curtain.alpha = 1f;
        await Attacca.EnterCrossLoadAsync();    // タイトルを眠らせ、ゲームを起こして初期化する
        _curtain.alpha = 0f;
        await Attacca.CompleteCrossLoadAsync(); // タイトルをアンロードする
    }
}
```

:::details 段階操作の状態遷移表（Enter / Complete / Cancel）
| 今の段階 | `Enter` | `Complete` | `Cancel` |
| --- | --- | --- | --- |
| `Preparing`（用意の途中） | 例外 | 例外 | ロードの終了を待って次のシーンを片付ける。`Prepare` は `false` を返す |
| `Ready`（用意が済んだ） | 次のシーンへ替える。`Overlap` では Active Scene だけを替える | 入れ替えてから前をアンロードする | 次のシーンを片付け、前のシーンを続ける |
| `Entered`（入れ替えた） | 何もせず `true` | 前をアンロードする | 前のシーンを起こし直し、次のシーンを片付ける |
| それ以外 | 例外 | 例外 | 例外 |

例外は `InvalidOperationException` です。一括の `CrossLoadAsync` の途中でも段階操作は使えません。
:::

### 複数シーンを優先度付きでまとめてロードする

```csharp
using System;
using SymphonyFramework.AttaccaModule;
using SymphonyFramework.Enum;
using UnityEngine;

public sealed class StageTransition : MonoBehaviour
{
    public async Awaitable EnterStageAsync()
    {
        Movimento[] requests =
        {
            new(nameof(SceneListEnum.StageField), priority: 10),
            new(nameof(SceneListEnum.StageHud), priority: 5),
        };

        IProgress<float> progress = new Progress<float>(ratio =>
        {
            // 全シーンの平均進捗（0.0〜1.0）
        });

        await Attacca.LoadAsync(requests, progress, destroyCancellationToken);
    }
}
```

### `IInitializeAsync` でロード完了前の非同期準備を保証する

シーンのルート GameObject に置いたコンポーネントへ `IInitializeAsync` を実装すると、`LoadAsync` は `InitializeAsync` の完了まで戻りません。1 つの GameObject に複数ある場合は並列に始めて全件待ちます。

```csharp
using System.Threading;
using System.Threading.Tasks;
using SymphonyFramework.AttaccaModule;
using UnityEngine;

public sealed class StageBootstrap : MonoBehaviour, IInitializeAsync
{
    Task IInitializeAsync.InitializeTask { get; set; }

    async Task IInitializeAsync.InitializeAsync()
    {
        await Task.Yield();
        // テーブル読込や敵配置など、ロードの完了前に終わらせたい初期化
    }
}
```

ロードキャンセル時に初期化も止めたい場合は、`InitializeAsync(CancellationToken token)` を追加実装します。実装するとトークン付きの方だけが呼ばれます。

## 機能一覧

| ID | 機能 | 使う API | 結果 |
| --- | --- | --- | --- |
| SCN-01 | ロード | `LoadAsync`（`Movimento` / シーン名 / それぞれの配列） | 成功で `true`。進捗を `IProgress<float>` へ通知 |
| SCN-02 | アンロード | `UnloadAsync`（シーン名 / シーン名の配列） | 成功で `true`。Suite 保持中を含む場合は何もしない |
| SCN-03 | Active Scene の切り替え | `SetActiveScene` | 指定した追跡シーンを Active にする |
| SCN-04 | ロード済みシーンの追跡 | `RegisterLoadedScene` | `Attacca` 外でロードされたシーンを優先度付きで追跡へ加える |
| SCN-05 | ロード完了の待機 | `WaitForLoadAsync` / `WhenLoaded` | ロード完了まで待つ、または完了後に 1 回だけ呼ぶ |
| SCN-06 | 状態の照会 | `GetSceneInfos` / `TryGetSceneInfo` / `TryGetState` / `IsLoaded` / `TryGetScene` | 名前、状態、優先度、進捗、Active かどうかを返す |
| SCN-07 | 初期化の待機 | `IInitializeAsync`（利用側が実装） | ロード完了の前に `InitializeAsync` を待つ |
| SCN-08 | Play 開始時の初期シーン処理 | `SceneLoadConfig`、Main Toolbar の `Symphony Framework > Scene Init` | 初期シーン → 初期 Suite をロードし、それ以外をアンロード |
| SCN-09 | Suite のロードとアンロード | `LoadAsync` / `UnloadAsync`（`SuiteAsset`） | 依存順にロードし、保持が残らないシーンだけアンロード |
| SCN-10 | Suite の状態の照会 | `GetSuiteInfos` / `TryGetSuiteInfo` / `IsLoaded`（`SuiteAsset`） | 名前、状態、進捗、保持シーン、段階数を返す |
| SCN-11 | シーンの切り替え | `CrossLoadAsync`（`Stretto` / `Movimento` と `SuiteAsset` / シーン名 2 つ） | 選んだ順序で次のシーンへ替える |
| SCN-12 | 段階を分けた切り替え | `PrepareCrossLoadAsync` / `EnterCrossLoadAsync` / `CompleteCrossLoadAsync` / `CancelCrossLoadAsync` | 裏で用意しておき合図で替える。途中で取り消せる |
| SCN-13 | 切り替えの状態の照会 | `TryGetStrettoInfo` | 段階、進捗、順序、前後のシーン名を返す |

## APIリファレンス

:::details `Attacca`（static）全メソッド一覧
| メソッド | 戻り値 | 説明 |
| --- | --- | --- |
| `LoadAsync(Movimento, IProgress<float> = null, LoadSceneMode = Additive, CancellationToken = default)` | `Awaitable<bool>` | 優先度付き 1 シーンロード |
| `LoadAsync(string sceneName, IProgress<float> = null, LoadSceneMode = Additive, int priority = 0, CancellationToken = default)` | `Awaitable<bool>` | 名前指定 1 シーンロード |
| `LoadAsync(Movimento[] requests, IProgress<float> = null, CancellationToken = default)` | `Awaitable<bool>` | 複数シーンを一括 Additive ロード |
| `LoadAsync(string[] sceneNames, IProgress<float> = null, CancellationToken = default)` | `Awaitable<bool>` | 複数シーンを一括 Additive ロード |
| `LoadAsync(SuiteAsset suite, IProgress<float> = null, CancellationToken = default)` | `Awaitable<bool>` | Suite の全シーンを依存順にロード |
| `UnloadAsync(string sceneName, IProgress<float> = null, CancellationToken = default)` | `Awaitable<bool>` | 1 シーンをアンロード（Suite 保持中は `false`） |
| `UnloadAsync(string[] sceneNames, IProgress<float> = null, CancellationToken = default)` | `Awaitable<bool>` | 複数シーンをアンロード（1 件でも Suite 保持中なら何もしない） |
| `UnloadAsync(SuiteAsset suite, IProgress<float> = null, CancellationToken = default)` | `Awaitable<bool>` | Suite の保持を解き、保持が残らないシーンをアンロード |
| `CrossLoadAsync(Stretto stretto, IProgress<float> = null, CancellationToken = default)` | `Awaitable<bool>` | 前後のシーンと順序を指定して切り替え |
| `CrossLoadAsync(Movimento from, Movimento to, CrossLoadOrderEnum order = LoadFirst, IProgress<float> = null, CancellationToken = default)` | `Awaitable<bool>` | 同上。`from` の優先度は使わない |
| `CrossLoadAsync(string fromSceneName, string toSceneName, CrossLoadOrderEnum order = LoadFirst, IProgress<float> = null, CancellationToken = default)` | `Awaitable<bool>` | 同上。シーン名だけで指定する |
| `CrossLoadAsync(SuiteAsset from, SuiteAsset to, …)` / `(Movimento from, SuiteAsset to, …)` / `(SuiteAsset from, Movimento to, …)` | `Awaitable<bool>` | 同上。Suite を含む切り替え |
| `PrepareCrossLoadAsync(Stretto stretto, IProgress<float> = null, CancellationToken = default)` | `Awaitable<bool>` | 次のシーンを用意して止める |
| `EnterCrossLoadAsync()` | `Awaitable<bool>` | 用意したシーンへ入れ替える |
| `CompleteCrossLoadAsync()` | `Awaitable<bool>` | 前のシーンをアンロードして終える |
| `CancelCrossLoadAsync()` | `Awaitable<bool>` | 次のシーンを片付け、前のシーンを続ける |
| `TryGetStrettoInfo(out StrettoInfo info)` | `bool` | 進行中の切り替えの状態を取得 |
| `SetActiveScene(string sceneName)` | `bool` | 追跡済みシーンを Active Scene へ切り替え |
| `RegisterLoadedScene(string sceneName, int priority)` | `bool` | 外部でロード済みのシーンを追跡へ追加 |
| `WaitForLoadAsync(string sceneName, CancellationToken = default)` | `Awaitable` | 対象シーンがロード完了するまで待機 |
| `WhenLoaded(string sceneName, Action action)` | `void` | 完了済みなら即実行、未完了なら完了時に 1 回呼ぶ |
| `TryGetScene(string sceneName, out Scene scene)` | `bool` | ロード済み Unity `Scene` を取得 |
| `IsLoaded(string sceneName)` | `bool` | ロード完了済みかどうかを返す |
| `TryGetState(string sceneName, out LoadStateEnum state)` | `bool` | 現在のロード状態を取得 |
| `TryGetSceneInfo(string sceneName, out LoadInfo sceneInfo)` | `bool` | 1 シーンの状態スナップショットを取得 |
| `GetSceneInfos()` | `IReadOnlyList<LoadInfo>` | 追跡中の全シーン状態を取得 |
| `IsLoaded(SuiteAsset suite)` | `bool` | Suite が追跡中かどうかを返す（ロード中も `true`） |
| `TryGetSuiteInfo(SuiteAsset suite, out SuiteInfo suiteInfo)` | `bool` | Suite の状態スナップショットを取得 |
| `TryGetSuiteInfo(string suiteName, out SuiteInfo suiteInfo)` | `bool` | Suite 名で状態スナップショットを取得 |
| `GetSuiteInfos()` | `IReadOnlyList<SuiteInfo>` | 追跡中の全 Suite の状態を取得 |
:::

:::details 値型・拡張点・例外の一覧
| 型 | 種別 | メンバー / 説明 |
| --- | --- | --- |
| `Movimento` | `readonly struct` | `Movimento(string sceneName, int priority = 0)`、`string SceneName`、`int Priority` |
| `Stretto` | `readonly struct` | `Stretto(from, to, CrossLoadOrderEnum order = LoadFirst)`、`bool HasFromSuite` / `HasToSuite`、`Movimento FromMovimento` / `ToMovimento`、`SuiteAsset FromSuite` / `ToSuite`、`CrossLoadOrderEnum Order` |
| `StrettoInfo` | `readonly struct` | `StrettoStateEnum State`、`float Progress`、`CrossLoadOrderEnum Order`、`IReadOnlyList<string> FromSceneNames` / `ToSceneNames` |
| `StrettoStateEnum` | `enum : int` | `Preparing` / `Ready` / `Entering` / `Entered` / `Completing` / `Canceling` |
| `CrossLoadOrderEnum` | `enum : int` | `LoadFirst` / `UnloadFirst` / `Parallel` / `Overlap` |
| `LoadInfo` | `readonly struct` | `string SceneName`, `LoadStateEnum State`, `int Priority`, `float Progress`, `bool IsActive` |
| `IInitializeAsync` | `interface` | `Task InitializeTask`、`bool IsDone`、`Task DoInitialize()` / `DoInitialize(CancellationToken)`、実装する `Task InitializeAsync()` / `InitializeAsync(CancellationToken)` |
| `InitializationException` | `Exception` | `string SceneName`, `string GameObjectName`, `Type InitializerType`, `InnerException` |
:::

## Play開始時の初期シーン処理

`SceneLoadConfig.asset` の「エディタでの再生時にシーンをリセットしてロードを実行するか」が有効なとき、Play 開始直後に次の順で処理します。

1. 「初期化時にロードするシーン」を設定順にロードする。
2. 「初期化時にロードする Suite」を設定順にロードする。
3. 1 と 2 のシーン、「リセットしてもアンロードされないシーン」のどれにも入らない追跡シーンをアンロードする。

1 か 2 のどちらかに失敗した場合は、3 のアンロードを行いません。

## 状態

| 状態（`LoadStateEnum`） | 意味 |
| --- | --- |
| `None` | 追跡していない |
| `Loading` | ロード中、または初期化中 |
| `Complete` | ロードと初期化が完了した |
| `Unloading` | アンロード中 |

## うまくいかないとき

> [!WARNING]
> **`InitializeAsync` の中で、自分自身のシーンの `LoadAsync` や `WaitForLoadAsync` を待たないでください。** 互いの完了を待ち合ってデッドロックします。自シーン完了後に動かしたい処理は `WhenLoaded` に登録してください。

:::details 症状別の原因と対処一覧（全 14 件）
| 起きること | この機能の動き | 対処 |
| --- | --- | --- |
| シーンが Build Settings に無い | `false` を返す | Build Settings の Scene List へ追加 |
| 依存注入か `IInitializeAsync` が失敗した | シーンを片付け `InitializationException` を投げる | `InnerException` で未登録型や例外を確認 |
| シーン名が null・空・空白 | `ArgumentException` を投げる | 呼び出し側の値を直す |
| ロードをキャンセルした | `OperationCanceledException` を投げ、他待機者が無ければ片付ける | 再ロードは片付け完了後に実行 |
| `InitializeAsync` で自シーンの完了を待った | 待ち合いで終了しない | `WhenLoaded` を使う |
| Suite 保持中のシーンを名前指定でアンロードした | 警告を出し何もせず `false` を返す | `Attacca.UnloadAsync(SuiteAsset)` を使う |
| 切り替えで次のシーンの初期化が失敗した | 次を片付け `InitializationException` を投げる | `InnerException` を確認 |
| 切り替えをキャンセルした | `LoadFirst`/`Overlap` は片付け後 `OperationCanceledException`。他は完遂 | 引き返すなら `LoadFirst`/`Overlap` |
| 前のシーンのアンロードに失敗した | `false` を返す | `UnloadAsync` で再試行 |
| 切り替え中に別のロード／アンロードを実行 | 警告を出し何もせず `false` | `CrossLoadAsync` 完了を待つ |
| 切り替え中に別の切り替えを開始 | `InvalidOperationException` | 完了を待つ |
| 段階操作へ `UnloadFirst` / `Parallel` を渡した | `ArgumentException` | 一括 `CrossLoadAsync` を使う |
| 同じシーンか同じ Suite へ切り替えた | `ArgumentException` | アンロードしてからロードし直す |
| `SceneManager.LoadScene` で遷移した | 優先度・注入・初期化待機が働かない | `Attacca` を使う（既存は `RegisterLoadedScene`） |
:::

## 守ること

- シーン名は Build Settings に登録済みであることを確かめ、可能なら `SceneListEnum` を使う。
- `CrossLoadAsync` を呼ぶスクリプトとフェード UI は、切り替えで消えない常駐シーンに置く。
- `CrossLoadAsync` で切り替えるシーンのサービスは `OnEnable` で登録、`OnDisable` で解除する。
- `PrepareCrossLoadAsync` が `true` を返したら `CompleteCrossLoadAsync` か `CancelCrossLoadAsync` で必ず終える。
- `Overlap` では前後のシーンで同じ型を登録せず、カメラと `AudioListener` は常駐シーンに置く。
- アンロードだけではアセットメモリは空かないため、必要なら `Resources.UnloadUnusedAssets` を呼ぶ。

## Editor機能

**入口**: `Window > SymphonyFramework > Symphony Administrator`

| パネル・メニュー | 内容 |
| --- | --- |
| `Attacca` パネル | 進行中の切り替え（段階・順序・進捗）、ロード済みシーン、Suite 欄（Play Mode のみ） |
| `SceneLoadConfig` Inspector | 初期シーン、初期 Suite、アンロードしないシーンの設定 |
| Main Toolbar `Symphony Framework > Scene Init` | Unity 6000.3+ で次回 Play Mode の初期シーン処理を有効/無効切替 |

![Play Mode 中の Symphony Administrator Attacca と Suite パネル](../Images/attacca/admin-panel.png)

## 確かめ方

- Play Mode 中に `Attacca` パネルを開き、ロードしたシーンが `Complete` になり、Active Scene が想定どおりか確認する。
- コードからは `Attacca.GetSceneInfos()` の結果をログへ出す。

## 関連

- [Partitura](./Partitura.md)
- [Suite](./Suite.md)
- [Architecture.md](../Architecture.md)
- [Deprecations.md](../Deprecations.md)
- [CHANGELOG.md](../../CHANGELOG.md)
