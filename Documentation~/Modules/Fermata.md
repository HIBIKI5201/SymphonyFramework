# Fermata

**カテゴリーごとにポーズ状態を切り替え**、通知やポーズに追従する待機処理・Tween を使えるようにします。名前は音楽の「延長記号（フェルマータ）」に由来します。

## 解決する課題と Before / After

`Time.timeScale = 0` で一律停止すると、**ポーズメニューのアニメーション・フェード・ボタン演出・ヒットストップの独立制御**がすべて巻き添えになって破綻します。`Fermata` は `IPausable` 派生 interface ごとに停止要因を管理し、「UI は動かしたままゲームプレイだけ止める」を実現します。

:::tabs
:::tab After（Fermata）
```csharp
using SymphonyFramework.FermataModule;

public interface IGameplayPausable : IPausable { }

// ゲームプレイだけ停止（UI・暗転・BGM は動き続ける）
Fermata.SetPause<IGameplayPausable>(true);

// ポーズ中の時間を除外して待機
await Fermata.WaitForSecondsAsync<IGameplayPausable>(1.5f, destroyCancellationToken);
```
:::tab Before（Time.timeScale = 0）
```csharp
Time.timeScale = 0f;
// Animator や Coroutine や Tween が全部止まるため、UI ごとに unscaledTime 対応が必要
// 複数要因（メニュー + 演出 + ヒットストップ）が重なると解除漏れバグが頻発
```
:::

- **すること**: カテゴリー単位・全体のポーズ切替と照会、`IPausable` への `Pause()` / `Resume()` 通知、ポーズ追従待機（Coroutine / 非同期 / 遅延 Destroy / 遅延 Invoke）
- **しないこと**: `Time.timeScale` の変更、Animator・物理・パーティクルの停止（`Pause()` 内で利用側が行う）、ポーズ画面の表示

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | `SymphonyFramework.FermataModule` |
| 主な公開型 | `Fermata` / `IPausable` / `Info` |
| メニューパス | `Window > SymphonyFramework > Symphony Administrator` の `Fermata` パネル |
| 設定の保存先 | `Project Settings > SymphonyFramework > Fermata`（カテゴリー名の登録） |

## クイックスタート

```csharp
using SymphonyFramework.FermataModule;
using UnityEngine;

// 1. カテゴリーを空 interface で定義（Project Settings からの自動生成も可能）
public interface IGameplayPausable : IPausable { }
public interface IUiPausable : IPausable { }

// 2. 止めたい対象に実装し、OnEnable / OnDisable で登録・解除
public sealed class Enemy : MonoBehaviour, IGameplayPausable
{
    private void OnEnable() => Fermata.Register(this);
    private void OnDisable() => Fermata.Unregister(this);

    public void Pause() { /* 移動・アニメーション停止 */ }
    public void Resume() { /* 再開処理 */ }
}

// 3. 操作・購読・ポーズ追従待機
Fermata.SetPause<IGameplayPausable>(true);
bool paused = Fermata.IsPaused<IGameplayPausable>();
await Fermata.WaitForSecondsAsync<IGameplayPausable>(1.0f, destroyCancellationToken);
```

## 仕組みとフロー

```mermaid
flowchart TB
  Root["IPausable (既定カテゴリー)"]
  World["IWorldPausable : IPausable"]
  Enemy["IEnemyPausable : IWorldPausable"]
  UI["IUiPausable : IPausable"]

  Root --> World --> Enemy
  Root --> UI

  Note1["SetPause<IWorldPausable>(true) → World と派生 Enemy が停止 (UI は継続)"]
  Note2["SetPauseAll(true) → 全カテゴリー停止"]
  Enemy -.-> Note1
  UI -.-> Note2
```

1. **カテゴリーは `IPausable` を継承した空の interface で表します。**
2. **複数要因をカウントします。** どれか 1 つでもポーズなら `Pause()`、すべて解除されたときだけ `Resume()` が呼ばれます。
3. **派生カテゴリーの対象は基底カテゴリーにも属します。** `SetPauseAll` でも `SetPause<IPausable>` でも止まります。
4. **通知は値が変わったときだけ出ます。** 同じ値を 2 回設定しても `Pause()` は 1 回しか呼ばれません。

## 使い分け

| やりたいこと | 使う API | 補足 |
| --- | --- | --- |
| 特定の役割だけ止める | `Fermata.SetPause<TCategory>(true)` | 派生先も含めて停止 |
| 全カテゴリーを一括停止 | `Fermata.SetPauseAll(true)` | 状態確認は `IsPausedAny()` |
| ポーズ時間を除外して待つ | `Fermata.WaitForSecondsAsync<TCategory>` | 解除後に残り時間を再開 |
| 絶対時間で待つ | `UnityEngine.Awaitable.WaitForSecondsAsync` | タイムアウト等、ポーズに左右されない待機 |

## 実践レシピ

### 階層カテゴリーと遅延破棄・ポーズ対応 Tween

```csharp
using SymphonyFramework.FermataModule;
using SymphonyFramework.Utility;
using UnityEngine;

public interface IWorldPausable : IPausable { }
public interface IEnemyPausable : IWorldPausable { }

public sealed class Projectile : MonoBehaviour, IEnemyPausable
{
    private void OnEnable()
    {
        Fermata.Register(this);

        // IEnemyPausable の停止時間を除外して 3 秒後に破棄（IWorldPausable 停止時も止まる）
        _ = Fermata.DestroyAsync<IEnemyPausable>(gameObject, 3.0f, destroyCancellationToken);

        _ = Tween.PausableTweening<Vector3, IEnemyPausable>(
            transform.position,
            pos => transform.position = pos,
            transform.position + transform.forward * 10f,
            3.0f,
            token: destroyCancellationToken);
    }

    private void OnDisable() => Fermata.Unregister(this);
    public void Pause() => enabled = false;
    public void Resume() => enabled = true;
}
```

## 機能一覧

| ID | 機能 | 使う API | 結果 |
| --- | --- | --- | --- |
| PAUSE-01 | 対象の登録 | `Fermata.Register` / `Fermata.Unregister` | 実装している全カテゴリーへ登録（重複登録でも通知は 1 回） |
| PAUSE-02 | カテゴリーのポーズ | `SetPause<TCategory>` / `IsPaused<TCategory>` | そのカテゴリー（と派生先）だけ停止・照会 |
| PAUSE-03 | 全体のポーズ | `SetPauseAll` / `IsPausedAny` | 全カテゴリーを停止・いずれか停止中か確認 |
| PAUSE-04 | 変化の購読 | `AddPauseChangedHandler<TCategory>` / `RemovePauseChangedHandler<TCategory>` | 状態変化時に `bool` 通知（型引数省略時は全体） |
| PAUSE-05 | ポーズ追従待機 | `WaitForSecondsAsync` / `WaitForSeconds` / `NextFrameAsync` / `WaitUntilAsync` | ポーズ中の時間を数えずに待機 |
| PAUSE-06 | ポーズ追従遅延処理 | `DestroyAsync` / `InvokeAsync` | ポーズ時間を除外した後に破棄・実行 |
| PAUSE-07 | 状態の照会 | `GetPauseInfo<TCategory>()` / `GetPauseInfo()` | 状態と件数のスナップショット |
| PAUSE-08 | カテゴリーの生成 | `Project Settings > SymphonyFramework > Fermata` | 登録名から空 interface を自動生成 |

## APIリファレンス

:::details `Fermata`（static）全メソッド・`IPausable` / `Info`
| メソッド | 引数 | 戻り値 | 説明・主な例外 |
| --- | --- | --- | --- |
| `Register` / `Unregister` | `IPausable pausable` | `void` | 全カテゴリー登録・解除 |
| `SetPause<TCategory>` / `IsPaused<TCategory>` | `bool isPaused` / なし | `void` / `bool` | カテゴリー停止・照会（非 interface で `ArgumentException`） |
| `SetPauseAll` / `IsPausedAny` | `bool isPaused` / なし | `void` / `bool` | 全カテゴリー停止・いずれか停止中か照会 |
| `AddPauseChangedHandler` / `RemovePauseChangedHandler` | `Action<bool> handler` | `void` | 全体（`<TCategory>` 版はカテゴリー）状態変化の購読・解除 |
| `GetPauseInfo()` / `GetPauseInfo<TCategory>()` | なし | `Info` | `IsPaused`, `PausableSubscriberCount`, `Category` |
| `NextFrameAsync` / `WaitForSeconds` / `WaitForSecondsAsync` / `WaitUntilAsync` | 各種（`<TCategory>` 版あり） | `Awaitable` / `IEnumerator` | ポーズ追従待機 |
| `DestroyAsync` / `InvokeAsync` | 対象・秒数・`CancellationToken` | `UnityEngine.Awaitable` | ポーズ時間を除いた後の破棄・呼び出し |

`IPausable` は `void Pause()` / `void Resume()`、`Info`（`readonly struct`）は `bool IsPaused` / `int PausableSubscriberCount` / `Type Category` を持ちます。
:::

## うまくいかないとき

| 起きること | この機能の動き | 対処 |
| --- | --- | --- |
| `SetPause<T>` へ具象クラスを渡した | `ArgumentException` | カテゴリー interface を渡す |
| ポーズ中に対象を登録した | さかのぼって `Pause()` を呼ばない | 登録時に `IsPaused<T>()` を確認して自分で止める |
| `Pause()` / `Resume()` が例外 | Console へ出し残りの通知を続行 | Console の例外を修正 |
| 解除忘れで呼ばれ続ける | 登録が残る | `GetPauseInfo<T>()` の件数を確認 |

## 守ること

- 登録は `OnEnable`、解除は `OnDisable` で行う。
- **非同期待機 API が返す `Awaitable` は 1 回しか `await` できない。** フィールドに保持しない。
- `Fermata` を Setup で OFF にしている場合、`Tween.PausableTweening` も `NotInitializedException` になる。

## Editor機能

### Fermata パネル

**入口**: `Window > SymphonyFramework > Symphony Administrator` の `Fermata` パネル（Play Mode 中のみ表示）。全体状態と `Categories` ごとの停止状態・購読件数を確認／切替できます。

![Play Mode 中の Symphony Administrator Fermata パネル（ポーズ中）](../Images/fermata/admin-panel.png)

### ポーズカテゴリーの生成

**入口**: `Project Settings > SymphonyFramework > Fermata`（CLI: `CommandLine.GeneratePauseCategories`、[コマンドラインからの実行](../EditorTools.md#コマンドラインからの実行)）

登録名（例：`Gameplay`）は `I` と `Pausable` で挟まれた `IGameplayPausable` として `Assets/Scripts/SymphonyFramework/PauseCategory/`（`SymphonyFramework.Enum` アセンブリ内）へ生成されます。**設定から消しても既存コード保護のためファイルは削除されません。**

## 確かめ方

- Play Mode 中に `Fermata > Categories` を開き、件数と切替時の `Pause()` / `Resume()` を確認する。
- シーン切替後に購読件数が減っていることで解除漏れゼロを確認する。

## 関連

- [Utility](./Utility.md)
- [Architecture.md](../Architecture.md)
- [Deprecations.md](../Deprecations.md)
- [CHANGELOG.md](../../CHANGELOG.md)
