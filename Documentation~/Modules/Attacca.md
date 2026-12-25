# Attacca

シーンを1つずつ、名前を並べて、または依存関係を持つ組（[Suite](./Suite.md)）としてロード・アンロードします。どれも`Attacca.LoadAsync`と`Attacca.UnloadAsync`へ渡すだけです。進捗、優先度によるActive Sceneの切り替え、ロードしたシーンへの依存注入と初期化の待機も扱います。名前はイタリア語で「切れ目なく次へ」。楽章の間を止めずに続ける指示のように、シーンを途切れさせずにつなぎます。1つのシーンは`Movimento`（楽章）、シーンの組は`Suite`（組曲）、シーンの切り替え方は`Stretto`（ストレット。前の主題が終わる前に次の声部が入る手法）で表します。

## 目的と範囲

シーン遷移の入口を1つにし、ロードしたシーンへの依存注入と初期化の完了までを待てるようにします。

- **すること**: シーン名を指定したロード・アンロード（単体・複数）、依存関係を持つシーンの組（[Suite](./Suite.md)）のロード・アンロード、順序を選べるシーンの切り替え、進捗の通知、優先度によるActive Sceneの選択、ルートGameObjectへの依存注入と`IInitializeAsync`の待機、追跡中のシーンの状態の照会、Play開始時の初期シーンと初期Suiteのロード
- **しないこと**: Build Settingsへのシーンの登録、ロード画面やフェードの表示

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | `SymphonyFramework.AttaccaModule`（`SuiteAsset`などSuiteの型は`SymphonyFramework.SuiteModule`） |
| 主な公開型 | `Attacca` / `Movimento` / `Stretto` / `StrettoInfo` / `CrossLoadOrderEnum` / `StrettoStateEnum` / `LoadInfo` / `LoadStateEnum` / `IInitializeAsync` / `InitializationException` / `SuiteAsset` / `SuiteInfo` |
| メニューパス | `Window > SymphonyFramework > Symphony Administrator` の `Attacca` パネル |
| 設定の保存先 | `Assets/Settings/SymphonyFramework/SceneLoadConfig.asset`（7.5以前から使うプロジェクトでは `Assets/Resources/SymphonyFramework/`） |

## 仕組みの要点

1. **シーンはいつもAdditiveでロードします。** `LoadSceneMode.Single`を指定すると、対象を眠らせてロードし、他の追跡シーンを眠らせてから対象を起こします。初期化が終わったところで他の追跡シーンをアンロードします。Suiteが保持しているシーンは眠らせず、残します。
2. **Active Sceneは優先度で決まります。** ロードしたシーンの優先度が今のActive Scene以上なら、初期化が終わった後にActiveにします。`LoadSceneMode.Single`だけは、消えるシーンへオブジェクトが生成されないよう、初期化の前にActiveにします。`Movimento`はシーン名と優先度を1つの値として持ちます。
3. **ロードはシーンの初期化が終わるまで完了しません。** ルートGameObjectの`IInjectable<T...>`へ[Partitura](./Partitura.md)から依存を注入し、`IInitializeAsync`の完了を待ってから`true`を返します。それまで状態は`Loading`のままで、`WhenLoaded`も呼びません。初期化に失敗したシーンは片付けて、ロード前の状態へ戻します。
4. **[Suite](./Suite.md)が保持しているシーンは、シーン名を指定してもアンロードしません。** 警告をログへ出して`false`を返します。`Attacca.UnloadAsync`へ`SuiteAsset`を渡して片付けます。
5. **同じシーンへの要求は1つにまとめます。** ロード中のシーンをもう一度ロードすると、進行中のロードの完了を一緒に待ちます。ロード中のアンロードと、アンロード中のロードは、前の処理が終わるのを待ってから始めます。
6. **キャンセルは、呼び出した側の待機だけを終えます。** 待つ側が1人もいなくなったロードは、終わった後に自動で片付けます。始まったアンロードは最後まで進みます。
7. **状態はスナップショットで読みます。** `GetSceneInfos`と`TryGetSceneInfo`が返す`LoadInfo`は、取得した時点の値から変わりません。

## 使い分け

| 状況 | 使う手段 | 理由 |
| --- | --- | --- |
| 1シーン・独立した複数シーンを追加でロードする | `Attacca.LoadAsync` | 優先度によるActive選択・依存注入・初期化待機を1本で行える |
| 前のシーンを次のシーンへ切り替える | `Attacca.CrossLoadAsync` | 順序を選べ、失敗したときの後始末まで行う |
| シーン間の依存順序や共有保持を管理したい | `Attacca.LoadAsync(SuiteAsset)`（[Suite](./Suite.md)） | `Depends On`で段階ロードし、参照カウントで共有シーンを保護できる |
| `SceneManager.LoadScene`の既存コードと混在する | `Attacca.RegisterLoadedScene` | 既存ロード済みシーンをAttaccaの優先度管理へ組み込める |

## 機能一覧

| ID | 機能 | 使うAPI | 結果 |
| --- | --- | --- | --- |
| SCN-01 | ロード | `LoadAsync`（`Movimento` / シーン名 / それぞれの配列） | 成功で`true`。進捗を`IProgress<float>`へ通知する |
| SCN-02 | アンロード | `UnloadAsync`（シーン名 / シーン名の配列） | 成功で`true`。Suiteが保持中のシーンを含む場合は何もせず`false` |
| SCN-03 | Active Sceneの切り替え | `SetActiveScene` | 指定した追跡シーンをActiveにする |
| SCN-04 | ロード済みシーンの追跡 | `RegisterLoadedScene` | `Attacca`を通さずにロードされたシーンを、優先度付きで追跡へ加える |
| SCN-05 | ロード完了の待機 | `WaitForLoadAsync` / `WhenLoaded` | 指定シーンのロード完了まで待つ、または完了後に1回だけ処理を呼ぶ |
| SCN-06 | 状態の照会 | `GetSceneInfos` / `TryGetSceneInfo` / `TryGetState` / `IsLoaded` / `TryGetScene` | 名前、状態、優先度、進捗、Activeかどうかを返す |
| SCN-07 | 初期化の待機 | `IInitializeAsync`（利用側が実装） | ロード完了の前に`InitializeAsync`を待つ |
| SCN-08 | Play開始時の初期シーン処理 | `SceneLoadConfig`、Main Toolbarの`Symphony Framework > Scene Init` | 初期シーン、続いて初期Suiteをロードし、それ以外の追跡シーンをアンロードする |
| SCN-09 | Suiteのロードとアンロード | `LoadAsync` / `UnloadAsync`（`SuiteAsset`） | 依存順にロードし、保持が残らないシーンだけをアンロードする。詳細は[Suite](./Suite.md) |
| SCN-10 | Suiteの状態の照会 | `GetSuiteInfos` / `TryGetSuiteInfo` / `IsLoaded`（`SuiteAsset`） | 名前、状態、進捗、保持シーン、段階数を返す |
| SCN-11 | シーンの切り替え | `CrossLoadAsync`（`Stretto` / `Movimento`と`SuiteAsset`の組み合わせ / シーン名2つ） | 選んだ順序で次のシーンへ替える。成功で`true` |
| SCN-12 | 段階を分けた切り替え | `PrepareCrossLoadAsync` / `EnterCrossLoadAsync` / `CompleteCrossLoadAsync` / `CancelCrossLoadAsync` | 裏で用意しておき、合図で替える。途中で取り消せる |
| SCN-13 | 切り替えの状態の照会 | `TryGetStrettoInfo` | 段階、進捗、順序、前後のシーン名を返す |

## クイックスタート

対象シーンをBuild Settingsへ追加してから、名前を指定してロードします。

```csharp
using System;
using SymphonyFramework.AttaccaModule;
using UnityEngine;
using UnityEngine.SceneManagement;

public async void OpenGameScene()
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
```

## 実践レシピ

### シーンを切り替える

`CrossLoadAsync`へ前後のシーンを渡します。順序を省くと`LoadFirst`になり、次のシーンの用意ができるまで前のシーンが動き続けます。

```csharp
using SymphonyFramework.AttaccaModule;
using UnityEngine;

public sealed class StageSwitcher : MonoBehaviour
{
    public async void GoToNextStage()
    {
        // 失敗した場合は、Stage1がそのまま続く。
        bool succeeded = await Attacca.CrossLoadAsync("Stage1", "Stage2");
    }

    public async void GoToLargeStage()
    {
        // 2つを同時にメモリへ載せない。途中は何も映らないため、先に画面を隠しておく。
        Stretto stretto = new(
            new Movimento("Stage1"),
            new Movimento("LargeStage", priority: 10),
            CrossLoadOrderEnum.UnloadFirst);

        // 先に消す順序では戻る先が無いため、失敗したときの行き先を用意する。
        if (!await Attacca.CrossLoadAsync(stretto)) { await Attacca.LoadAsync("Title"); }
    }
}
```

このスクリプトは、切り替えで消えないシーンに置きます。

| 順序 | 流れ | 途中の画面 | 次のシーンのロードに失敗したとき |
| --- | --- | --- | --- |
| `LoadFirst`（既定） | 次を眠らせてロード → 前を眠らせ、次を起こす → 前をアンロード | 前のシーン | 前のシーンがそのまま続く |
| `UnloadFirst` | 前をアンロード → 次をロード | 何も映らない | 前後どちらも残らない |
| `Parallel` | 前を眠らせる → 前のアンロードと次のロードを同時に始める | 何も映らない | 前後どちらも残らない |
| `Overlap` | 次を動く状態でロード → 前をアンロード | 前後の両方 | 前のシーンがそのまま続く |

「眠らせる」は、シーンのルートGameObjectを非アクティブにすることです。眠らせてロードしたシーンでは`Awake`と`OnEnable`が1回走り、続けて`OnDisable`が走ります。`Start`は起こすまで走りません。

進捗は、次のシーンのロードの進み具合です。前のシーンにサービスを`OnEnable`で登録し`OnDisable`で解除するComponentがあれば、`Overlap`以外では同じ型の登録が次のシーンのものへ入れ替わります。

`SuiteAsset`も前後のどちらにでも渡せます。前後の両方にあるシーンは、どの順序でも落とさず、眠らせません。次のSuiteは、依存の段階順に起こして初期化します（[Suite](./Suite.md#suiteを切り替える)）。

### 裏で用意し、合図で切り替える

切り替えを「用意」「入れ替え」「完了」に分けると、その間に暗転や演出を挟めます。使える順序は`LoadFirst`と`Overlap`です。

```csharp
using SymphonyFramework.AttaccaModule;
using UnityEngine;

public sealed class TitleMenu : MonoBehaviour
{
    [SerializeField] private CanvasGroup _curtain;

    private bool _isReady;

    private async void Start()
    {
        // タイトルを動かしたまま、ゲームを眠らせて用意する。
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

このスクリプトと幕のUIも、切り替えで消えないシーンに置きます。

| 今の段階 | `Enter` | `Complete` | `Cancel` |
| --- | --- | --- | --- |
| `Preparing`（用意の途中） | 例外 | 例外 | ロードの終了を待って次のシーンを片付ける。`Prepare`は`false`を返す |
| `Ready`（用意が済んだ） | 次のシーンへ替える。`Overlap`ではActive Sceneだけを替える | 入れ替えてから前をアンロードする | 次のシーンを片付け、前のシーンを続ける |
| `Entered`（入れ替えた） | 何もせず`true` | 前をアンロードする | 前のシーンを起こし直し、次のシーンを片付ける |
| それ以外 | 例外 | 例外 | 例外 |

例外は`InvalidOperationException`です。一括の`CrossLoadAsync`の途中でも、段階操作は使えません。

### 複数シーンを優先度付きでまとめてロードする

`Movimento[]`を渡すと、各シーンの優先度を保ったまま並列ロードし、初期化完了後に最も優先度が高いシーンをActive Sceneへ設定します。

```csharp
using System;
using SymphonyFramework.AttaccaModule;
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

### `IInitializeAsync`でロード完了前の非同期準備を保証する

シーンのルートGameObjectに置いたコンポーネントへ`IInitializeAsync`を実装すると、`LoadAsync`は`InitializeAsync`の完了まで戻りません。1つのGameObjectに複数の`IInitializeAsync`を置いた場合は、すべてを同時に始めて全件を待ちます。

```csharp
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

ロードが取り消されたときに初期化も止めたい場合は、`InitializeAsync(CancellationToken token)`も実装します。実装すると、トークンを受け取る方だけが呼ばれます。

```csharp
Task IInitializeAsync.InitializeAsync() => Task.CompletedTask; // 必須のため残す。ロードからは呼ばれない

async Task IInitializeAsync.InitializeAsync(CancellationToken token)
{
    await Task.Delay(1000, token);
}
```

## APIリファレンス

### `Attacca`（static）

| メソッド | 戻り値 | 説明 |
| --- | --- | --- |
| `LoadAsync(Movimento, IProgress<float> = null, LoadSceneMode = Additive, CancellationToken = default)` | `Awaitable<bool>` | 優先度付き1シーンロード |
| `LoadAsync(string sceneName, IProgress<float> = null, LoadSceneMode = Additive, int priority = 0, CancellationToken = default)` | `Awaitable<bool>` | 名前指定1シーンロード |
| `LoadAsync(Movimento[] requests, IProgress<float> = null, CancellationToken = default)` | `Awaitable<bool>` | 複数シーンを一括Additiveロード |
| `LoadAsync(string[] sceneNames, IProgress<float> = null, CancellationToken = default)` | `Awaitable<bool>` | 複数シーンを一括Additiveロード |
| `LoadAsync(SuiteAsset suite, IProgress<float> = null, CancellationToken = default)` | `Awaitable<bool>` | Suiteの全シーンを依存順にロード |
| `UnloadAsync(string sceneName, IProgress<float> = null, CancellationToken = default)` | `Awaitable<bool>` | 1シーンをアンロード（Suite保持中は`false`） |
| `UnloadAsync(string[] sceneNames, IProgress<float> = null, CancellationToken = default)` | `Awaitable<bool>` | 複数シーンをアンロード（1件でもSuite保持中なら何もしない） |
| `UnloadAsync(SuiteAsset suite, IProgress<float> = null, CancellationToken = default)` | `Awaitable<bool>` | Suiteの保持を解き、保持が残らないシーンをアンロード |
| `CrossLoadAsync(Stretto stretto, IProgress<float> = null, CancellationToken = default)` | `Awaitable<bool>` | 前後のシーンと順序を指定して切り替え |
| `CrossLoadAsync(Movimento from, Movimento to, CrossLoadOrderEnum order = LoadFirst, IProgress<float> = null, CancellationToken = default)` | `Awaitable<bool>` | 同上。`from`の優先度は使わない |
| `CrossLoadAsync(string fromSceneName, string toSceneName, CrossLoadOrderEnum order = LoadFirst, IProgress<float> = null, CancellationToken = default)` | `Awaitable<bool>` | 同上。シーン名だけで指定する |
| `CrossLoadAsync(SuiteAsset from, SuiteAsset to, …)` / `(Movimento from, SuiteAsset to, …)` / `(SuiteAsset from, Movimento to, …)` | `Awaitable<bool>` | 同上。Suiteを含む切り替え。残りの引数は同じ |
| `PrepareCrossLoadAsync(Stretto stretto, IProgress<float> = null, CancellationToken = default)` | `Awaitable<bool>` | 次のシーンを用意して止める |
| `EnterCrossLoadAsync()` | `Awaitable<bool>` | 用意したシーンへ入れ替える |
| `CompleteCrossLoadAsync()` | `Awaitable<bool>` | 前のシーンをアンロードして終える。まだなら入れ替えから行う |
| `CancelCrossLoadAsync()` | `Awaitable<bool>` | 次のシーンを片付け、前のシーンを続ける |
| `TryGetStrettoInfo(out StrettoInfo info)` | `bool` | 進行中の切り替えの状態を取得 |
| `SetActiveScene(string sceneName)` | `bool` | 追跡済みシーンをActive Sceneへ切り替え |
| `RegisterLoadedScene(string sceneName, int priority)` | `bool` | 外部でロード済みのシーンを追跡へ追加 |
| `WaitForLoadAsync(string sceneName, CancellationToken = default)` | `Awaitable` | 対象シーンがロード完了するまで待機 |
| `WhenLoaded(string sceneName, Action action)` | `void` | 完了済みなら即実行、未完了なら完了時に1回呼ぶ |
| `TryGetScene(string sceneName, out Scene scene)` | `bool` | ロード済みUnity `Scene`を取得 |
| `IsLoaded(string sceneName)` | `bool` | ロード完了済みかどうかを返す |
| `TryGetState(string sceneName, out LoadStateEnum state)` | `bool` | 現在のロード状態を取得 |
| `TryGetSceneInfo(string sceneName, out LoadInfo sceneInfo)` | `bool` | 1シーンの状態スナップショットを取得 |
| `GetSceneInfos()` | `IReadOnlyList<LoadInfo>` | 追跡中の全シーン状態を取得 |
| `IsLoaded(SuiteAsset suite)` | `bool` | Suiteが追跡中かどうかを返す（ロード中も`true`） |
| `TryGetSuiteInfo(SuiteAsset suite, out SuiteInfo suiteInfo)` | `bool` | Suiteの状態スナップショットを取得。同名の別アセットは対象にしない |
| `TryGetSuiteInfo(string suiteName, out SuiteInfo suiteInfo)` | `bool` | Suite名で状態スナップショットを取得 |
| `GetSuiteInfos()` | `IReadOnlyList<SuiteInfo>` | 追跡中の全Suiteの状態を取得 |

### 値型・拡張点・例外

| 型 | 種別 | メンバー / 説明 |
| --- | --- | --- |
| `Movimento` | `readonly struct` | `Movimento(string sceneName, int priority = 0)`、`string SceneName`、`int Priority` |
| `Stretto` | `readonly struct` | `Stretto(from, to, CrossLoadOrderEnum order = LoadFirst)`（`from`と`to`は`Movimento`か`SuiteAsset`）、`bool HasFromSuite` / `HasToSuite`、`Movimento FromMovimento` / `ToMovimento`、`SuiteAsset FromSuite` / `ToSuite`、`CrossLoadOrderEnum Order` |
| `StrettoInfo` | `readonly struct` | `StrettoStateEnum State`、`float Progress`、`CrossLoadOrderEnum Order`、`IReadOnlyList<string> FromSceneNames` / `ToSceneNames` |
| `StrettoStateEnum` | `enum : int` | `Preparing` / `Ready` / `Entering` / `Entered` / `Completing` / `Canceling` |
| `CrossLoadOrderEnum` | `enum : int` | `LoadFirst` / `UnloadFirst` / `Parallel` / `Overlap` |
| `LoadInfo` | `readonly struct` | `string SceneName`, `LoadStateEnum State`, `int Priority`, `float Progress`, `bool IsActive` |
| `IInitializeAsync` | `interface` | `Task InitializeTask`、`bool IsDone`（成功して終わった場合だけ`true`）、`Task DoInitialize()` / `DoInitialize(CancellationToken token)`、実装する`Task InitializeAsync()` / `InitializeAsync(CancellationToken token)`（後者は任意） |
| `InitializationException` | `Exception` | `string SceneName`, `string GameObjectName`, `Type InitializerType`, `InnerException` |

## Play開始時の初期シーン処理

`SceneLoadConfig.asset`の「エディタでの再生時にシーンをリセットしてロードを実行するか」が有効なとき、Play開始直後に次の順で処理します。

1. 「初期化時にロードするシーン」を設定順にロードする。
2. 「初期化時にロードするSuite」を設定順にロードする。
3. 1と2のシーン、「リセットしてもアンロードされないシーン」のどれにも入らない追跡シーンをアンロードする。

1か2のどちらかに失敗した場合は、3のアンロードを行いません。置き換え先が揃わないまま今のシーンを捨てないためです。

## 状態

`LoadInfo.State`は`LoadStateEnum`の値をとります。

| 状態 | 意味 |
| --- | --- |
| `None` | 追跡していない |
| `Loading` | ロード中、または初期化中 |
| `Complete` | ロードと初期化が完了した |
| `Unloading` | アンロード中 |

## うまくいかないとき

| 起きること | この機能の動き | 対処 |
| --- | --- | --- |
| シーンがBuild Settingsに無い | `false`を返す | Build SettingsのScene Listへ追加する |
| 依存注入か`IInitializeAsync`が失敗した | シーンを片付けて`InitializationException`を投げる。`LoadSceneMode.Single`では前のシーンを起こして続ける | `InnerException`を見て、注入する型が登録済みか、初期化処理が例外を投げていないかを確かめる |
| シーン名がnull・空・空白 | `ArgumentException`を投げる | 呼び出し側の値を直す |
| ロードをキャンセルした | `OperationCanceledException`を投げる。同じロードを待つ呼び出しが他に無ければ、ロードの終了を待ってシーンを片付ける | すぐにロードし直してもよい。片付けを待ってからロードする |
| `InitializeAsync`の中で、自分のシーンの`LoadAsync`か`WaitForLoadAsync`を待った | 互いの完了を待ち合い、ロードが終わらない | 自分のシーンの完了を待つ処理は、`WhenLoaded`へ登録する |
| Suiteが保持しているシーンをアンロードした | 警告をログへ出し、何もせず`false`を返す | `Attacca.UnloadAsync`へ`SuiteAsset`を渡し、Suiteごとアンロードする |
| 切り替えで次のシーンの初期化が失敗した | 次のシーンを片付けて`InitializationException`を投げる。`LoadFirst`と`Overlap`では前のシーンが続く | `InnerException`を見て原因を直す |
| 切り替えをキャンセルした | `LoadFirst`と`Overlap`は、ロードの終了を待って次のシーンを片付け、`OperationCanceledException`を投げる。入れ替えを始めた後と、`UnloadFirst`・`Parallel`の開始後は、キャンセルを無視して最後まで進む | 引き返す可能性があるなら`LoadFirst`か`Overlap`を選ぶ |
| 前のシーンのアンロードに失敗した | `false`を返す。`UnloadFirst`は前のシーンのまま、それ以外は次のシーンで続ける | `UnloadAsync`で前のシーンをもう一度アンロードする |
| 切り替え中に、対象のシーンをロード・アンロードした、または`LoadSceneMode.Single`でロードした | 警告をログへ出し、何もせず`false`を返す | `CrossLoadAsync`の完了を待つ |
| 切り替え中に、別の切り替えを始めた | `InvalidOperationException`を投げる | `CrossLoadAsync`の完了を待つ |
| 段階操作へ`UnloadFirst`か`Parallel`を渡した | `ArgumentException`を投げる | `CrossLoadAsync`を使う |
| 同じシーンか同じSuiteへ切り替えた | `ArgumentException`を投げる。優先度だけを変えても同じ | アンロードしてからロードし直す |
| `SceneManager.LoadScene`で遷移した | 優先度、依存注入、`IInitializeAsync`が働かない | `Attacca`を使う。既にロード済みのシーンは`RegisterLoadedScene`で追跡へ加える |

## 守ること

- シーン名をコードへ書く前に、Build SettingsのScene Listにあることを確かめる。[AutoEnumGenerator](./AutoEnumGenerator.md)の`SceneListEnum`を使うと綴りの誤りを防げる。
- シーン遷移は原則`Attacca`を使う。
- 今のシーンを残したい場合は`LoadSceneMode.Additive`を使う。
- `LoadSceneMode.Additive`のロードで、`InitializeAsync`の中からオブジェクトを生成するときは、親か生成先のシーンを指定する。指定しないと、その時点のActive Sceneへ入る。
- `LoadSceneMode.Single`でロードするシーンは、いったん眠ってから起きる。`OnEnable`が2回走っても困らないように書く。
- `CrossLoadAsync`を呼ぶスクリプトとフェード用のUIは、切り替えで消えないシーンに置く。前のシーンに置くと、完了した時点で自身が破棄されている。
- `CrossLoadAsync`で切り替えるシーンのサービスは、`OnEnable`で登録し`OnDisable`で解除する。`Awake`と`OnDestroy`で行うと、前のシーンが残っている間の登録が拒まれる。
- `PrepareCrossLoadAsync`が`true`を返したら、`CompleteCrossLoadAsync`か`CancelCrossLoadAsync`で必ず終える。終えるまで別の切り替えは始められない。
- `Overlap`では、前後のシーンで同じ型を登録しない。カメラと`AudioListener`は、切り替えで消えないシーンに置く。
- `Awake`で`DontDestroyOnLoad`へ移したオブジェクトは眠らない。
- アンロードだけではアセットのメモリは空かない。必要なら`Resources.UnloadUnusedAssets`を呼ぶ。
- 追跡中のシーン名が分からないときは`GetSceneInfos()`、既知のシーンだけを調べるときは`TryGetSceneInfo`を使う。

## Editor機能

**入口**: `Window > SymphonyFramework > Symphony Administrator`

| パネル・メニュー | 内容 |
| --- | --- |
| Attacca | 進行中のシーンの切り替え（段階、順序、進捗、前後のシーン）と、ロード済みシーン、進行中のロード。下の`Suite`欄に、追跡中のSuiteの状態、進捗、保持しているシーン |
| `SceneLoadConfig`のInspector | 初期シーン、初期Suite、アンロードしないシーンを設定する |
| Main Toolbar の `Symphony Framework > Scene Init` | 次回のPlay Mode開始時に初期シーン処理を実行するか切り替える |

`Attacca`パネルはPlay Mode中のみ内容を持ちます。Edit Modeでは未接続状態を表示します。

`Scene Init`はUnity 6000.3以降で使えます。メインツールバー右側の音符アイコン付き`Symphony Framework`プルダウンから選びます。変更は`SceneLoadConfig.asset`へ保存され、Inspectorの「エディタでの再生時にシーンをリセットしてロードを実行するか」と同じ設定です。Play Mode開始後の変更は、次のPlay Mode開始から反映されます。

## 確かめ方

- Play Mode中に`Attacca`パネルを開き、ロードしたシーンの状態が`Complete`になり、Activeのシーンが想定どおりかを見る。
- コードから確かめる場合は`Attacca.GetSceneInfos()`の結果をログへ出す。

## 関連

- [Partitura](./Partitura.md)
- [Suite](./Suite.md)
- [Architecture.md](../Architecture.md)
- [Deprecations.md](../Deprecations.md)
- [CHANGELOG.md](../../CHANGELOG.md)
