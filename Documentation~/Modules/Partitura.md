# Partitura

シーンを跨いでサービスや Component を共有し、コンストラクタ注入と `IInjectable` への依存注入を行います。名前は音楽の「総譜（スコア）」。すべてのパートを 1 枚で束ねるように、ゲーム全体で共有する依存をまとめて結びます。

## 解決する課題と Before / After

`FindObjectOfType` の多用や、あちこちに生える `static Instance`（Singleton 地獄）は、シーン遷移時の参照切れ・初期化順の破綻・テスト困難を引き起こします。`Partitura` は **登録・取得・注入を一か所に集約** し、安全なライフサイクル管理を実現します。

:::tabs
:::tab After（Partitura）
```csharp
using SymphonyFramework.PartituraModule;
using UnityEngine;

public sealed class ScoreService : MonoBehaviour
{
    private void OnEnable() => Partitura.Register(this, LifetimeEnum.Scene);
    private void OnDisable() => Partitura.Unregister(this);
}

// 受け取り側（Attacca ロード時に自動注入、または Partitura.Get<ScoreService>()）
public sealed class ScoreHud : MonoBehaviour, IInjectable<ScoreService>
{
    private ScoreService _score;
    public void Inject(ScoreService score) => _score = score;
}
```
:::tab Before（素の Singleton / FindObjectOfType）
```csharp
using UnityEngine;

public sealed class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance { get; private set; }
    private void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject); // シーン単位の寿命管理が困難
    }
}
// 受け取り側は ScoreManager.Instance や FindFirstObjectByType へ強結合
```
:::

- **すること**: 型ごとのインスタンス登録と解除、同期・非同期の取得、コンストラクタ注入、`IInjectable<T...>` への依存注入、シーンローカルと永続の区別
- **しないこと**: 同一型の複数登録、登録解除時の自動 `Dispose`（必要な場合は `Destroy`）、フレームワーク外オブジェクトの自動注入（動的 `Instantiate` 後は `Partitura.Inject` を呼ぶ）

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | `SymphonyFramework.PartituraModule` |
| 主な公開型 | `Partitura` / `Component` / `PartituraReference<T>` / `IInjectable` / `LifetimeEnum` / `RegistrationInfo` / `NotRegisteredException` |
| メニューパス | `Window > SymphonyFramework > Symphony Administrator` の `Partitura` パネル |
| 設定の保存先 | `UserSettings/SymphonyFramework/UserSettingConfig.asset`（ログ設定） |

## クイックスタート

登録と解除は、同じライフサイクルの対（`OnEnable` / `OnDisable`）として書きます。

```csharp
using SymphonyFramework.PartituraModule;
using UnityEngine;

public sealed class GameSession : MonoBehaviour
{
    private void OnEnable() => Partitura.Register(this, LifetimeEnum.Scene);
    private void OnDisable() => Partitura.Unregister(this);
}

// 同期取得 / 非同期待機
GameSession session = Partitura.Get<GameSession>();
GameSession awaited = await Partitura.GetAsync<GameSession>(grace: 10, token: destroyCancellationToken);
```

## 仕組みとフロー

```mermaid
flowchart TB
  Reg["Partitura.Register(instance, LifetimeEnum)"] --> Store["型 → インスタンス台帳"]
  Store --> Get["Get / TryGet (同期)"]
  Store --> Async["GetAsync / TryGetAsync / WhenRegistered (待機)"]
  Store --> Ctor["CreateInstance (ピュア C# コンストラクタ注入)"]
  Store --> Inj["IInjectable / Partitura.Inject (MonoBehaviour 注入)"]
  Attacca["Attacca シーンロード"] -.->|"ルート GameObject へ自動呼び出し"| Inj
```

1. **1 つの型につき 1 つのインスタンスを登録します。** 重複登録では `Register` が `false` を返します。
2. **登録方式は 2 つです。** `LifetimeEnum.Scene` は参照のみ登録、`LifetimeEnum.Persistent` は `UnityEngine.Component` を永続管理オブジェクト配下へ移動します。
3. **注入経路は生成元で選びます。** ピュア C# は `CreateInstance<T>()`、シーンルートは `IInjectable<T...>`（`Attacca` が自動呼出）、動的 `Instantiate` は `Partitura.Inject(...)`。
4. **Source Generator で高速化しています。** `IInjectable<T...>` と `CreateInstance` 対象型の注入コードはコンパイル時に自動生成され、生成できない型（`private` 入れ子型など）はリフレクションで処理されます。
5. **破棄済み Unity Object は未登録として扱います。** シーンアンロード時に残った登録も自動で取り除かれます。

## 使い分け

| したいこと | 使う API | 未登録・未初期化時の動き |
| --- | --- | --- |
| 必ず登録済みのはずの依存を取る | `Partitura.Get<T>()` | `NotRegisteredException` / `NotInitializedException` |
| 無ければ代替処理へ進みたい | `Partitura.TryGet<T>(out T)` | `false` を返す（例外なし） |
| 相手が登録されるまで非同期で待つ | `Partitura.GetAsync<T>(grace, token)` | 期限切れで `TimeoutException` |
| 登録を待ちつつ失敗しても例外にしない | `Partitura.TryGetAsync<T>(grace, token)` | 期限切れで `(false, null)` を返す |
| 登録された瞬間に 1 回だけコールバックを受ける | `Partitura.WhenRegistered<T>(Action<T>)` | 既に登録済みなら即座に呼ばれる |
| フィールドにキャッシュし破棄済みなら取り直す | `PartituraReference<T>` | `Get` は例外、`TryGet` は `false` |

## 実践レシピ

### コンストラクタ注入と登録を組み合わせる

```csharp
using SymphonyFramework.PartituraModule;

public sealed class BattleService
{
    private readonly ScoreBoard _scoreBoard;
    private readonly int _retryCount;

    // public コンストラクタのうち引数が最も多いものが選ばれる。
    // 既定値を持つ引数は未登録のとき既定値が使われる。
    public BattleService(ScoreBoard scoreBoard, int retryCount = 3)
    {
        _scoreBoard = scoreBoard;
        _retryCount = retryCount;
    }
}

BattleService service = Partitura.CreateInstance<BattleService>();
Partitura.Register(service, LifetimeEnum.Scene);
```

### シーンのルート Component へ自動注入する

```csharp
using SymphonyFramework.PartituraModule;
using UnityEngine;

public sealed class PlayerHud : MonoBehaviour, IInjectable<GameSession>
{
    private GameSession _session;
    public void Inject(GameSession session) => _session = session;
}
```

### `UnityEngine` と同名の `Component` を併用する

```csharp
using SymphonyFramework.PartituraModule;
using UnityEngine;
using PartituraComponent = SymphonyFramework.PartituraModule.Component;
```

## 機能一覧

| ID | 機能 | 使う API | 結果 |
| --- | --- | --- | --- |
| SL-01 | 登録と解除 | `Register` / `Unregister` / `Destroy` | 型ごとに 1 件を登録する。`instance` 版は同一参照時のみ解除・破棄 |
| SL-02 | 重複時の自動解放 | `RegisterWithAutoDispose` | 重複時に候補を `Dispose` または GameObject 破棄 |
| SL-03 | 取得 | `Get` / `TryGet` | 必須なら `Get`（例外）、任意なら `TryGet`（`false`） |
| SL-04 | 登録の待機 | `GetAsync` / `TryGetAsync` / `WhenRegistered` | 登録されるまで待つ、または登録後に処理を呼ぶ |
| SL-05 | コンストラクタ注入 | `Partitura.CreateInstance<T>()` | 引数を登録済みインスタンスから解決して生成 |
| SL-06 | `IInjectable` への注入 | `Partitura.Inject(...)` | `Inject` へ登録済みインスタンスを渡す（シーンルートは `Attacca` 自動） |
| SL-07 | Inspector からの登録 | `Component` | `Auto Register` 有効時に `Start` より前に登録 |
| SL-08 | 取得結果のキャッシュ | `PartituraReference<T>` | 初回だけ取得して保持し、破棄済みなら取り直す |
| SL-09 | 登録状態の一覧 | `GetRegistrationInfos` / `TryGetRegistrationInfo` / `IsRegistered` | 型・インスタンス・登録方式のスナップショット |

## APIリファレンス

:::details `Partitura`（static）メソッド一覧
| メソッド | 戻り値 | 主な用途・備考 |
| --- | --- | --- |
| `Register<T>(T instance, LifetimeEnum type = DEFAULT_LIFETIME)` | `bool` | 型 `T` へ登録。重複時は `false` |
| `Register(Type type, object instance, LifetimeEnum lifetime = DEFAULT_LIFETIME)` | `bool` | 実行時の `Type` キーで登録 |
| `RegisterWithAutoDispose<T>(T, LifetimeEnum)` / `(Type, object, LifetimeEnum)` | `bool` | 重複時に候補を自動 `Dispose` / GameObject 破棄 |
| `Unregister<T>()` / `(Type)` / `<T>(T instance)` | `bool` | 登録解除。`instance` 版は同一参照時のみ |
| `Destroy<T>()` / `<T>(T instance)` | `bool` | 解除と同時に `IDisposable` / `UnityEngine.Component` を破棄 |
| `Get<T>()` | `T` | 必須取得。未登録なら `NotRegisteredException` |
| `TryGet<T>(out T result)` | `bool` | 任意取得 |
| `GetAsync<T>(byte grace = 120, CancellationToken token = default)` | `Awaitable<T>` | 最大 `grace` 秒待機。期限切れで `TimeoutException` |
| `TryGetAsync<T>(byte grace = 120, CancellationToken token = default)` | `Awaitable<(bool success, T result)>` | 例外を投げず `(false, null)` を返す |
| `WhenRegistered<T>(Action<T> action)` | `void` | 登録済みなら即実行、未登録なら登録後に 1 回呼ぶ |
| `Inject<T0>(IInjectable<T0>)`（`T0..T3` まで 4 種） | `void` | 登録済みサービスを解決して `Inject` を実行 |
| `CreateInstance<T>()` / `CreateInstance(Type)` | `T` / `object` | コンストラクタ引数を自動解決して生成 |
| `IsRegistered<T>()` / `<T>(T)` / `(Type)` | `bool` | 登録有無を確認 |
| `GetRegistrationInfos()` / `TryGetRegistrationInfo(Type, out RegistrationInfo)` | 一覧 / `bool` | 登録状態のスナップショットを取得 |
:::

:::details 補助型・例外・Source Generator 警告（SYMPHONY0001〜0004）
| 型 | 種別 | メンバー / 説明 |
| --- | --- | --- |
| `LifetimeEnum` | `enum : byte` | `Scene`（参照のみ） / `Persistent`（永続管理オブジェクト配下へ移動） |
| `RegistrationInfo` | `readonly struct` | `Type ServiceType`, `object Instance`, `LifetimeEnum Lifetime` |
| `PartituraReference<T>` | `sealed class` | `Get()`, `GetAsync(byte grace = 120, CancellationToken)`, `TryGet(out T)` |
| `Component` | `MonoBehaviour` | `Auto Register` 有効で `Start` 前に登録 |
| `NotRegisteredException` | `Exception` | `Type ServiceType` で欠落型を参照可能 |

| 診断 ID | 内容 | 対処 |
| --- | --- | --- |
| `SYMPHONY0001` | 抽象型・interface・値型を渡した | 具象クラスを渡す |
| `SYMPHONY0002` | `public` コンストラクタが無い | `public` コンストラクタを用意 |
| `SYMPHONY0003` | 引数最多の `public` コンストラクタが複数ある | 1 つに絞るか引数数を変える |
| `SYMPHONY0004` | 必須引数をたどると循環依存 | 一方を `IInjectable<T...>` で受け取る |
:::

## うまくいかないとき

| 起きること | この機能の動き | 対処 |
| --- | --- | --- |
| 同じ型を 2 回登録した | `Register` が `false` を返す | 先に解除するか、`RegisterWithAutoDispose` を使う |
| 必須の型が未登録 | `Get` が `NotRegisteredException` | 任意の依存なら `TryGet` を使う |
| 待機が期限を過ぎた | `GetAsync` が `TimeoutException` | 登録タイミングを Partitura パネルで確認 |
| 待機をキャンセルした | `OperationCanceledException` | 呼び出し側で捕捉する |
| `CreateInstance` の引数が未登録 | `NotRegisteredException` | 先に依存を登録するか既定値を付ける |
| `WhenRegistered` 内で例外 | 残り待機者を呼び終えてから `Register` 元へ伝播 | 待機側で例外を捕捉する |
| Play Mode 終了後に解除・照会 | `false`・空一覧を返す | 何もしなくてよい |
| 初期化前に登録・必須取得 | `NotInitializedException` | Play 開始後の初期化完了後に呼ぶ |

## 守ること

- 基本形は `OnEnable` で `Register`、`OnDisable` で `Unregister`。
- 非 Unity クラスは `LifetimeEnum.Scene` でも自動解除されないため、登録側で必ず `Unregister` を呼ぶ。
- 実行時に `Instantiate` したオブジェクトには自分で `Partitura.Inject(...)` を呼ぶ。
- `CreateInstance` の戻り値を共有したい場合は、自分で `Register` へ渡す。
- 6.x の `ServiceLocator` からの移行は [Migration7.md](../Migration7.md) を参照。

## Editor機能

- **Partitura パネル**（`Window > SymphonyFramework > Symphony Administrator`）: Play Mode 中に登録済みインスタンス一覧を確認できます。
- **ログ設定**（`Project Settings > SymphonyFramework`）: `Register` / `Get` / `Unregister・Destroy` のログ出力を個人設定（`UserSettings/`、**版管理対象外**）で切り替えられます。

![Play Mode 中の Symphony Administrator Partitura パネル](../Images/partitura/admin-panel.png)

## 確かめ方

- Play Mode 中に `Partitura` パネルを開き、登録した型が一覧に出ることを確認する。
- 順序を追いたい場合はログ設定の `Register` と `Get` を有効にして Console を見る。

## 関連

- [Attacca](./Attacca.md)
- [Architecture.md](../Architecture.md)
- [Deprecations.md](../Deprecations.md)
- [CHANGELOG.md](../../CHANGELOG.md)
