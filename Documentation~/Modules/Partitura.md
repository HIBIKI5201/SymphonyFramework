# Partitura

シーンを跨いでサービスやComponentを共有し、コンストラクタ注入と`IInjectable`への依存注入を行います。名前は音楽の「総譜（スコア）」。すべてのパートを1枚で束ねるように、ゲーム全体で共有する依存をまとめて結びます。

## 目的と範囲

`FindObjectOfType`や乱立するSingletonを使わずに、共有するインスタンスのライフサイクルと依存の解決を一か所で管理します。

- **すること**: 型ごとのインスタンス登録と解除、同期・非同期の取得、コンストラクタ注入、`IInjectable<T...>`への依存注入、シーンローカルと永続のライフサイクル区別
- **しないこと**: インターフェースや具象型の複数登録、登録解除時の自動`Dispose`（必要な場合は`Destroy`）、フレームワーク外オブジェクトの自動注入（実行時に`Instantiate`したものは`Partitura.Inject`を呼ぶ）

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | `SymphonyFramework.PartituraModule` |
| 主な公開型 | `Partitura` / `Component` / `PartituraReference<T>` / `IInjectable` / `LifetimeEnum` / `RegistrationInfo` / `NotRegisteredException` |
| メニューパス | `Window > SymphonyFramework > Symphony Administrator` の `Partitura` パネル |
| 設定の保存先 | `UserSettings/SymphonyFramework/UserSettingConfig.asset`（Partituraのログ設定） |

## 仕組みの要点

1. **1つの型につき1つのインスタンスを登録します。** 同じ型を2つ目に登録しようとすると`Register`は`false`を返し、候補は呼び出し側の持ち物のまま残ります。
2. **登録方式は2つです。** `LifetimeEnum.Scene`は参照だけを登録し、`LifetimeEnum.Persistent`は`UnityEngine.Component`を永続管理オブジェクトの配下へ移します。
3. **注入の経路は、生成を誰が握るかで選びます。** 自分で生成するピュアC#の型は`Partitura.CreateInstance<T>()`、Unityがシーン読込時に生成するものは`IInjectable<T...>`、実行時に`Instantiate`したものは`Partitura.Inject(...)`です。
4. **登録状態はスナップショットで読みます。** `GetRegistrationInfos`と`TryGetRegistrationInfo`が返す`RegistrationInfo`は、取得した時点の値から変わりません。
5. **注入の処理はコンパイル時に生成します。** `IInjectable<T...>`を実装した型と、`CreateInstance`へ渡した型の処理を、パッケージ同梱のSource Generatorが利用側のアセンブリへ生成します。設定や属性は要りません。生成できない型（`private`の入れ子の型、`IInjectable<T...>`を2種類以上実装した型など）は実行時のリフレクションで処理し、結果は同じです。
6. **破棄されたUnity Objectは未登録として扱います。** 登録したまま破棄しても、`IsRegistered`は`false`になり、同じ型を登録し直せます。残った登録は、シーンのアンロード時に取り除きます。
7. **`CreateInstance`が必ず失敗する型は、コンパイル時に警告します。** 警告の一覧は「コンストラクタ注入の警告」にあります。

## 使い分け

| したいこと | 使うAPI | 未登録・未初期化時の動き |
| --- | --- | --- |
| 必ず登録済みのはずの依存を取る | `Partitura.Get<T>()` | `NotRegisteredException` / `NotInitializedException` |
| 無ければ代替処理へ進みたい | `Partitura.TryGet<T>(out T)` | `false`を返す（例外なし） |
| 相手が登録されるまで非同期で待つ | `Partitura.GetAsync<T>(grace, token)` | 期限切れで`TimeoutException` |
| 登録を待ちつつ失敗しても例外にしない | `Partitura.TryGetAsync<T>(grace, token)` | 期限切れで`(false, null)`を返す |
| 登録された瞬間に1回だけコールバックを受ける | `Partitura.WhenRegistered<T>(Action<T>)` | 既に登録済みなら即座に呼ばれる |
| フィールドにキャッシュし破棄済みなら取り直す | `PartituraReference<T>` | `Get`は例外、`TryGet`は`false` |

## 機能一覧

| ID | 機能 | 使うAPI | 結果 |
| --- | --- | --- | --- |
| SL-01 | 登録と解除 | `Register` / `Unregister` / `Destroy` | 型ごとに1件を登録する。`Destroy`は登録を解除し、インスタンスも解放する。インスタンスを渡す`Unregister(instance)`・`Destroy(instance)`は、現在の登録と同じ参照のときだけ動く |
| SL-02 | 重複時の自動解放 | `RegisterWithAutoDispose` | 型が重複したとき、候補を`Dispose`またはGameObject破棄する |
| SL-03 | 取得 | `Get` / `TryGet` | 必須なら`Get`（無ければ例外）、任意なら`TryGet`（無ければ`false`） |
| SL-04 | 登録の待機 | `GetAsync` / `TryGetAsync` / `WhenRegistered` | 登録されるまで待つ、または登録後に処理を呼ぶ |
| SL-05 | コンストラクタ注入 | `Partitura.CreateInstance<T>()` | 引数を登録済みのインスタンスから解決して生成する |
| SL-06 | `IInjectable`への注入 | `Partitura.Inject(...)` | `Inject`メソッドへ登録済みのインスタンスを渡す。シーンのルートには`Attacca`が自動で行う |
| SL-07 | Inspectorからの登録 | `Component` | `Auto Register`を有効にしたComponentを、同じフレームの`Start`より前に登録する |
| SL-08 | 取得結果のキャッシュ | `PartituraReference<T>` | 初回だけ`Partitura`から取得し、以降は保持した参照を返す。保持した参照が破棄済みなら取り直す |
| SL-09 | 登録状態の一覧 | `GetRegistrationInfos` / `TryGetRegistrationInfo` / `IsRegistered` | 型、インスタンス、登録方式のスナップショットを返す。`IsRegistered(instance)`は同じ参照が登録されているかを返す |

## クイックスタート

登録と解除は、同じライフサイクルの対として書きます。

```csharp
using SymphonyFramework.PartituraModule;
using UnityEngine;

public sealed class GameSession : MonoBehaviour
{
    private void OnEnable()
    {
        Partitura.Register(this, LifetimeEnum.Scene);
    }

    private void OnDisable()
    {
        Partitura.Unregister(this);
    }
}
```

```csharp
GameSession session = Partitura.Get<GameSession>();
GameSession awaited = await Partitura.GetAsync<GameSession>(
    grace: 10,
    token: destroyCancellationToken);
```

## 実践レシピ

### コンストラクタ注入と登録を組み合わせる

ピュアC#のサービスは`CreateInstance<T>()`で生成し、必要に応じてそのまま`Register`へ渡して共有します。

```csharp
using SymphonyFramework.PartituraModule;

public sealed class BattleService
{
    private readonly ScoreBoard _scoreBoard;
    private readonly int _retryCount;

    // publicコンストラクタのうち引数が最も多いものが選ばれる。
    // 既定値を持つ引数は、未登録のとき既定値が使われる。
    public BattleService(ScoreBoard scoreBoard, int retryCount = 3)
    {
        _scoreBoard = scoreBoard;
        _retryCount = retryCount;
    }
}

BattleService service = Partitura.CreateInstance<BattleService>();
Partitura.Register(service, LifetimeEnum.Scene);
```

### コンストラクタ注入の警告

`CreateInstance<T>()`または`CreateInstance(typeof(T))`へ渡した型を調べ、実行しても必ず失敗するものをUnityのConsoleとIDEへ警告します。

| ID | 内容 | 対処 |
| --- | --- | --- |
| `SYMPHONY0001` | 抽象型、interface、値型を渡した | 生成できる具象クラスを渡す |
| `SYMPHONY0002` | `public`なコンストラクタが無い | `public`なコンストラクタを1つ用意する |
| `SYMPHONY0003` | 引数が最多の`public`コンストラクタが2つ以上ある | `public`なコンストラクタを1つに絞るか、引数の数を変える |
| `SYMPHONY0004` | コンストラクタの必須の引数をたどると循環する | 一方の依存を`IInjectable<T...>`で後から受け取る |

依存が登録されているかは実行時まで決まらないため、警告の対象にしません。未登録なら、実行時に`NotRegisteredException`が足りない型を示します。

### シーンのルートComponentへ自動注入する

`IInjectable<T0...T3>`を実装した`MonoBehaviour`がシーンのルートにあると、`Attacca`でのシーンロード完了前に自動で`Inject`が呼ばれます。実行時に`Instantiate`した場合は自分で`Partitura.Inject(...)`を呼びます。

```csharp
using SymphonyFramework.PartituraModule;
using UnityEngine;

public sealed class PlayerHud : MonoBehaviour, IInjectable<GameSession>
{
    private GameSession _session;

    public void Inject(GameSession session)
    {
        _session = session;
    }
}
```

### `UnityEngine`と同名の`Component`を併用する

`SymphonyFramework.PartituraModule`にはInspector登録用の`Component`があります。`using UnityEngine;`と同じファイルで`Component`を参照する場合はエイリアスで区別してください。

```csharp
using SymphonyFramework.PartituraModule;
using UnityEngine;
using PartituraComponent = SymphonyFramework.PartituraModule.Component;
```

## APIリファレンス

### `Partitura`（static）

| メソッド | 戻り値 | 主な用途・備考 |
| --- | --- | --- |
| `Register<T>(T instance, LifetimeEnum type = DEFAULT_LIFETIME)` | `bool` | 型`T`へ登録。重複時は`false` |
| `Register(Type type, object instance, LifetimeEnum lifetime = DEFAULT_LIFETIME)` | `bool` | 実行時の`Type`キーで登録 |
| `RegisterWithAutoDispose<T>(T, LifetimeEnum)` / `(Type, object, LifetimeEnum)` | `bool` | 重複時に候補を自動`Dispose`／GameObject破棄 |
| `Unregister<T>()` / `(Type)` / `<T>(T instance)` | `bool` | 登録解除。`instance`版は同一参照のときだけ解除 |
| `Destroy<T>()` / `<T>(T instance)` | `bool` | 解除と同時に`IDisposable`／`UnityEngine.Component`を破棄 |
| `Get<T>()` | `T` | 必須取得。未登録なら`NotRegisteredException` |
| `TryGet<T>(out T result)` | `bool` | 任意取得 |
| `GetAsync<T>(byte grace = 120, CancellationToken token = default)` | `Awaitable<T>` | 登録されるまで最大`grace`秒待つ。期限切れで`TimeoutException` |
| `TryGetAsync<T>(byte grace = 120, CancellationToken token = default)` | `Awaitable<(bool success, T result)>` | 待機失敗時に例外を投げず`(false, null)`を返す |
| `WhenRegistered<T>(Action<T> action)` | `void` | 登録済みなら即実行、未登録なら登録後に1回呼ぶ |
| `Inject<T0>(IInjectable<T0>)`（`T0..T3`まで4種） | `void` | 登録済みサービスを解決して`Inject`を実行 |
| `CreateInstance<T>()` / `CreateInstance(Type)` | `T` / `object` | コンストラクタ引数を自動解決してインスタンス生成 |
| `IsRegistered<T>()` / `<T>(T)` / `(Type)` | `bool` | 登録有無を確認 |
| `GetRegistrationInfos()` / `TryGetRegistrationInfo(Type, out RegistrationInfo)` |一覧 / `bool` | 登録状態のスナップショットを取得 |

### 補助型・例外・Enum

| 型 | 種別 | メンバー / 説明 |
| --- | --- | --- |
| `LifetimeEnum` | `enum : byte` | `Scene`（参照のみ登録） / `Persistent`（永続管理オブジェクトの子へ移動） |
| `RegistrationInfo` | `readonly struct` | `Type ServiceType`, `object Instance`, `LifetimeEnum Lifetime` |
| `PartituraReference<T>` | `sealed class` | `Get()`, `GetAsync(byte grace = 120, CancellationToken)`, `TryGet(out T)` |
| `Component` | `MonoBehaviour` | GameObjectへ付けて`Auto Register`を有効にすると`Start`前に登録 |
| `NotRegisteredException` | `Exception` | `Type ServiceType` プロパティで欠落したサービス型を参照可能 |

## うまくいかないとき

| 起きること | この機能の動き | 対処 |
| --- | --- | --- |
| 同じ型を2回登録した | `Register`が`false`を返す。候補は解放しない | 古い登録を解除してから登録する。候補を捨ててよいなら`RegisterWithAutoDispose`を使う |
| 必須の型が未登録 | `Get`が`NotRegisteredException`を投げる | 任意の依存なら`TryGet`を使う |
| 待機が期限を過ぎた | `GetAsync`が`TimeoutException`を投げる。`TryGetAsync`は`false`を返す | 登録側が`grace`（秒）の間に登録しているか、Partituraパネルで確かめる |
| 待機をキャンセルした | `OperationCanceledException`を投げる（`TryGetAsync`も同じ） | 呼び出し側で捕捉する |
| `CreateInstance`の引数を解決できない | 既定値の無い引数が未登録なら`NotRegisteredException`。インスタンスは作らない | 依存を先に登録するか、引数へ既定値を付ける |
| `CreateInstance`の候補が決まらない | 引数の数が同じ`public`コンストラクタが並ぶと`InvalidOperationException` | `public`なコンストラクタを1つに絞る |
| `WhenRegistered`などの登録待ちの処理が例外を投げた | 残りの待機もすべて実行してから、`Register`の呼び出し元へ例外を伝える。複数なら`AggregateException`にまとめる。登録は有効なまま残る | 待機側の処理で例外を捕捉する |
| Play Mode終了後に解除・照会した | `Unregister`、`Destroy`、`IsRegistered`、`TryGet`、`GetRegistrationInfos`、`TryGetRegistrationInfo`は`false`・空一覧を返す | 何もしなくてよい。`OnDestroy`や`OnDisable`で初期化状態を確認する必要は無い |
| 初期化前に登録・必須取得・待機をした | `Register`系、`Get`、`GetAsync`、`TryGetAsync`、`WhenRegistered`が`NotInitializedException`を投げる | Edit Modeや、Play Mode開始時の初期化より前から呼んでいないか確かめる |

## 守ること

- 基本形は`OnEnable`で`Register`、`OnDisable`で`Unregister`。`Register`はその場で反映される。
- Unity Objectではない通常のクラスは、`LifetimeEnum.Scene`で登録してもシーンのアンロードでは解除されない。登録した側で`Unregister`を呼ぶ。
- `LifetimeEnum.Persistent`は`UnityEngine.Component`を管理オブジェクトの配下へ移すため、シーンローカルなオブジェクトには使わない。
- 任意の依存は`TryGet<T>`、必須の依存は`Get<T>`を使う。`null`を返す取得は無い。
- 実行時に`Instantiate`したオブジェクトには`Partitura.Inject(...)`を自分で呼ぶ。`Attacca`が自動で注入するのは、ロードしたシーンのルートにある`IInjectable<T...>`だけである。
- `CreateInstance`の戻り値を共有したい場合は、自分で`Register`へ渡す。
- 6.x の`ServiceLocator`・`ServiceInjector`からの移行方法は[Migration7.md](../Migration7.md)と[CHANGELOG.md](../../CHANGELOG.md)にある。

## Editor機能

### Partitura パネル

**入口**: `Window > SymphonyFramework > Symphony Administrator`

| パネル | 内容 |
| --- | --- |
| Partitura | 登録済みインスタンスの一覧と登録状態 |

Play Mode中のみ内容を持ちます。Edit Modeでは未接続状態を表示します。

### ログ設定

**入口**: `Project Settings > SymphonyFramework`

| 項目 | 内容 |
| --- | --- |
| Register | インスタンスの登録ログを出力するか |
| Get | インスタンスの取得ログを出力するか |
| Unregister / Destroy | インスタンスの解除・破棄ログを出力するか |

**保存先**: `UserSettings/SymphonyFramework/UserSettingConfig.asset`。開発者ごとの設定のため、**版管理へ含めないでください。**

## 確かめ方

- Play Mode中に`Partitura`パネルを開き、登録した型が一覧に出ることを確かめる。
- 登録や取得の順序を追う場合は、ログ設定の`Register`と`Get`を有効にしてConsoleを見る。
- コードから確かめる場合は`Partitura.GetRegistrationInfos()`の結果をログへ出す。

## 関連

- [Attacca](./Attacca.md)
- [Architecture.md](../Architecture.md)
- [Deprecations.md](../Deprecations.md)
- [CHANGELOG.md](../../CHANGELOG.md)
