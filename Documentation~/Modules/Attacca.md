# Attacca

シーンを1つずつ、名前を並べて、または依存関係を持つ組（[Suite](./Suite.md)）としてロード・アンロードします。どれも`Attacca.LoadAsync`と`Attacca.UnloadAsync`へ渡すだけです。進捗、優先度によるActive Sceneの切り替え、ロードしたシーンへの依存注入と初期化の待機も扱います。名前はイタリア語で「切れ目なく次へ」。楽章の間を止めずに続ける指示のように、シーンを途切れさせずにつなぎます。1つのシーンは`Movimento`（楽章）、シーンの組は`Suite`（組曲）で表します。

## 目的と範囲

シーン遷移の入口を1つにし、ロードしたシーンへの依存注入と初期化の完了までを待てるようにします。

- **すること**: シーン名を指定したロード・アンロード（単体・複数）、依存関係を持つシーンの組（[Suite](./Suite.md)）のロード・アンロード、進捗の通知、優先度によるActive Sceneの選択、ルートGameObjectへの依存注入と`IInitializeAsync`の待機、追跡中のシーンの状態の照会、Play開始時の初期シーンと初期Suiteのロード
- **しないこと**: Build Settingsへのシーンの登録、ロード画面の表示

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | `SymphonyFramework.AttaccaModule`（`SuiteAsset`などSuiteの型は`SymphonyFramework.SuiteModule`） |
| 主な公開型 | `Attacca` / `Movimento` / `LoadInfo` / `LoadStateEnum` / `IInitializeAsync` / `InitializationException` / `SuiteAsset` / `SuiteInfo` |
| メニューパス | `Window > SymphonyFramework > Symphony Administrator` の `Attacca` パネル |
| 設定の保存先 | `Assets/Settings/SymphonyFramework/SceneLoadConfig.asset`（7.5以前から使うプロジェクトでは `Assets/Resources/SymphonyFramework/`） |

## 仕組みの要点

1. **シーンはいつもAdditiveでロードします。** `LoadSceneMode.Single`を指定すると、対象をAdditiveでロードした後に他の追跡シーンをアンロードします。
2. **Active Sceneは優先度で決まります。** ロードしたシーンの優先度が今のActive Scene以上ならActiveにします。`Movimento`はシーン名と優先度を1つの値として持ちます。
3. **ロードはシーンの初期化が終わるまで完了しません。** ルートGameObjectの`IInjectable<T...>`へ[Partitura](./Partitura.md)から依存を注入し、`IInitializeAsync`の完了を待ってから`true`を返します。
4. **[Suite](./Suite.md)が保持しているシーンは、シーン名を指定してもアンロードしません。** 警告をログへ出して`false`を返します。`Attacca.UnloadAsync`へ`SuiteAsset`を渡して片付けます。
5. **状態はスナップショットで読みます。** `GetSceneInfos`と`TryGetSceneInfo`が返す`LoadInfo`は、取得した時点の値から変わりません。

## 使い分け

| 状況 | 使う手段 | 理由 |
| --- | --- | --- |
| 1シーン・独立した複数シーンを切り替える | `Attacca.LoadAsync` | 優先度によるActive選択・依存注入・初期化待機を1本で行える |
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

シーンのルートGameObjectに置いたコンポーネントへ`IInitializeAsync`を実装すると、`LoadAsync`は`DoInitialize`完了まで戻りません。

```csharp
using System.Threading.Tasks;
using SymphonyFramework.AttaccaModule;
using UnityEngine;

public sealed class StageBootstrap : MonoBehaviour, IInitializeAsync
{
    Task IInitializeAsync.InitializeTask { get; set; }

    async Task IInitializeAsync.DoInitialize()
    {
        await Task.Yield();
        // テーブル読込や敵配置など、シーン有効化前に終わらせたい初期化
    }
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
| `LoadInfo` | `readonly struct` | `string SceneName`, `LoadStateEnum State`, `int Priority`, `float Progress`, `bool IsActive` |
| `IInitializeAsync` | `interface` | `Task InitializeTask`, `Task DoInitialize()` |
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
| `Loading` | ロード中 |
| `Complete` | ロードが完了した |
| `Unloading` | アンロード中 |

## うまくいかないとき

| 起きること | この機能の動き | 対処 |
| --- | --- | --- |
| シーンがBuild Settingsに無い | `false`を返す | Build SettingsのScene Listへ追加する |
| 依存注入か`IInitializeAsync`が失敗した | `InitializationException`を投げる | `InnerException`を見て、注入する型が登録済みか、初期化処理が例外を投げていないかを確かめる |
| シーン名がnull・空・空白 | `ArgumentException`を投げる | 呼び出し側の値を直す |
| Suiteが保持しているシーンをアンロードした | 警告をログへ出し、何もせず`false`を返す | `Attacca.UnloadAsync`へ`SuiteAsset`を渡し、Suiteごとアンロードする |
| `SceneManager.LoadScene`で遷移した | 優先度、依存注入、`IInitializeAsync`が働かない | `Attacca`を使う。既にロード済みのシーンは`RegisterLoadedScene`で追跡へ加える |

## 守ること

- シーン名をコードへ書く前に、Build SettingsのScene Listにあることを確かめる。[AutoEnumGenerator](./AutoEnumGenerator.md)の`SceneListEnum`を使うと綴りの誤りを防げる。
- シーン遷移は原則`Attacca`を使う。
- 今のシーンを残したい場合は`LoadSceneMode.Additive`を使う。
- 追跡中のシーン名が分からないときは`GetSceneInfos()`、既知のシーンだけを調べるときは`TryGetSceneInfo`を使う。

## Editor機能

**入口**: `Window > SymphonyFramework > Symphony Administrator`

| パネル・メニュー | 内容 |
| --- | --- |
| Attacca | ロード済みシーンと進行中のロード。下の`Suite`欄に、追跡中のSuiteの状態、進捗、保持しているシーン |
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
