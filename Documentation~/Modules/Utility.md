# Utility

非同期処理、Tween、文字列、Component、VisualElement を補助するクラス群です。特定のサブシステムに依存せず、単体で使えます。

## 解決する課題と Before / After

Unity 標準の `Awaitable` は 1 回しか `await` できず、`WhenAll` / `WhenAny` / タイムアウト / 値補間 / 親・子検索のたびに定型コードが増えます。`Utility` はこれらを短く安全に書ける共通部品としてまとめます。

:::tabs
:::tab After（Utility）
```csharp
using System;
using SymphonyFramework.Utility;
using UnityEngine;
using Awaitable = SymphonyFramework.Utility.Awaitable;

// タイムアウト付き待機＋並列完了待ち＋ポーズ追従/非追従 Tween を統一的に書ける
await Awaitable.WithTimeout(
    ct => Awaitable.WaitUntil(() => Time.timeSinceLevelLoad > 0.5f, ct),
    TimeSpan.FromSeconds(5),
    destroyCancellationToken);

await Tween.Tweening(0f, v => Debug.Log(v), 1f, 0.3f, token: destroyCancellationToken);
```
:::tab Before（素の Unity API）
```csharp
// CancellationTokenSource のリンク・タイムアウト変換・補間コルーチンを毎回手書き
float t = 0f;
while (t < 0.3f)
{
    t += Time.deltaTime;
    Debug.Log(Mathf.Lerp(0f, 1f, t / 0.3f));
    await Awaitable.NextFrameAsync(destroyCancellationToken);
}
```
:::

- **すること**: 低アロケーション非同期 `SymphonyTask`、`Awaitable` 合成・タイムアウト・`Task` 相互変換、値補間 `Tween`、リッチテキスト操作 `StringUtil`、Component 取得拡張 `ComponentUtil`、UI Toolkit 基底 `VisualElement`
- **しないこと**: `Awaitable` 版の `WhenAny`（`SymphonyTask.WhenAny` を使用）、ポーズへの追従（[Fermata](./Fermata.md) の待機 API や `Tween.PausableTweening` を使用）

> [!IMPORTANT]
> **`Awaitable` と `VisualElement` は Unity 標準と型名が重なります。** `using SymphonyFramework.Utility;` を使うファイルでは `using Awaitable = SymphonyFramework.Utility.Awaitable;` または完全修飾名 `UnityEngine.Awaitable` / `UnityEngine.UIElements.VisualElement` で曖昧参照（`CS0104`）を防いでください。

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | `SymphonyFramework.Utility` |
| 主な公開型 | `SymphonyTask` / `SymphonyTaskCompletionSource` / `Awaitable` / `Tween` / `StringUtil` / `ComponentUtil` / `VisualElement` |
| メニューパス | なし |
| 設定の保存先 | なし |

## 用途別クイックナビ（使い分け）

| やりたいこと | 使う型・API | 補足 |
| --- | --- | --- |
| ポーズに関係ない非同期合成・タイムアウト | `Utility.Awaitable`（`WhenAll`, `WithTimeout`, `WaitUntil`） | ポーズ時間を除く待機は `Fermata.WaitForSecondsAsync` |
| 毎フレーム呼ぶなど割り当てを抑えたい非同期 | `SymphonyTask` / `SymphonyTask<T>` | 1 回待つだけなら `UnityEngine.Awaitable` でも可 |
| 1 つの処理を複数箇所から待つ・保存する | `SymphonyTask.Preserve()` | `UnityEngine.Awaitable` は 1 回消費限定 |
| 最初に終わった処理だけ待つ | `SymphonyTask.WhenAny` | 残りは共通トークンでキャンセルする |
| コールバックやイベントを待機する | `SymphonyTaskCompletionSource` | 複数箇所から待てる |
| 待たずに実行し失敗だけログへ出す | `SymphonyTask.Forget()` | キャンセルはエラー扱いしない |
| `Task` ライブラリと相互変換する | `Awaitable.AsTask` / `Awaitable.FromTask` | `FromTask` は完了後にメインスレッドへ戻る |
| ポーズ中も動く UI アニメーション | `Tween.Tweening<T>` | ポーズ連動は `Tween.PausableTweening` |
| コード主導の UI Toolkit パネル | `Utility.VisualElement` 継承 | Resources / Addressables の UXML 自動読込対応 |

## クイックスタート

```csharp
using System;
using SymphonyFramework.Utility;
using UnityEngine;
using Awaitable = SymphonyFramework.Utility.Awaitable;

public sealed class StartupSequence : MonoBehaviour
{
    private async UnityEngine.Awaitable Start()
    {
        await Awaitable.WithTimeout(
            ct => Awaitable.WaitUntil(() => Time.timeSinceLevelLoad > 0.5f, ct),
            TimeSpan.FromSeconds(5),
            destroyCancellationToken);

        await Awaitable.WhenAll(
            Tween.Tweening(0f, v => Debug.Log(v), 1f, 0.3f, token: destroyCancellationToken),
            UnityEngine.Awaitable.WaitForSecondsAsync(0.2f, destroyCancellationToken));
    }
}
```

## 仕組みの要点

1. **`Awaitable` は 1 回消費が原則です。** `WhenAll` や `AsTask` に渡したインスタンスを複数回 `await` してはいけません。
2. **`SymphonyTask` は値型で状態を再利用します。** 回収済みのタスクを再度 `await` すると `InvalidOperationException` になります。
3. **`Tween` は `int`, `float`, `Vector2`, `Vector3`, `Quaternion`, `Color` を補間します。**

## 実践レシピ

### `SymphonyTask.WhenAny` で先に終わった方を待つ

```csharp
using System.Threading;
using SymphonyFramework.Utility;

public sealed class ConfirmDialog
{
    private readonly SymphonyTaskCompletionSource _submitted = new();
    public void OnSubmit() => _submitted.TrySetResult();

    public async SymphonyTask<bool> WaitForSubmitAsync(float seconds, CancellationToken token)
    {
        using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(token);
        int winner = await SymphonyTask.WhenAny(_submitted.Task, DelayAsync(seconds, linked.Token));
        linked.Cancel();
        return winner == 0;
    }

    private static async SymphonyTask DelayAsync(float seconds, CancellationToken token) =>
        await UnityEngine.Awaitable.WaitForSecondsAsync(seconds, token);
}
```

### `VisualElement` サブクラスで UI Toolkit パネルを作る

```csharp
using SymphonyFramework.Utility;
using UnityEngine.UIElements;

[UxmlElement]
public sealed partial class PauseBannerElement : SymphonyFramework.Utility.VisualElement
{
    public PauseBannerElement() : base(
        path: "UI/PauseBanner",
        initializeType: InitializeTypeEnum.All,
        loadType: LoadTypeEnum.Addressable)
    {
    }
}
```

同期読込方式（`Resources`）では派生コンストラクタ本体より先に `Initialize_S` が呼ばれるため、フィールドを使う場合は `startsImmediately: false` を渡して `CreateAsync<T>()` で生成します。

### Component 検索とリッチテキスト整形

```csharp
using System.Collections.Generic;
using SymphonyFramework.Utility;
using UnityEngine;

public sealed class LabelHelper : MonoBehaviour
{
    private readonly List<Collider> _childColliders = new();

    private void Awake()
    {
        CanvasGroup group = gameObject.GetOrAddComponent<CanvasGroup>();
        group.alpha = 1f;
        transform.GetComponentsInChildrenExcludeSelf(_childColliders);

        string alert = "Warning".AddRichTextColor(Color.yellow).AddRichTextBold();
        Debug.Log($"{alert} (colliders: {_childColliders.Count})");
    }
}
```

## 機能一覧

| ID | 型 | 機能 |
| --- | --- | --- |
| UTIL-01 | `Awaitable` | `Completed` / `FromResult`、`WhenAll`、`WaitUntil` / `WaitWhile`、`WithTimeout`、`AsTask` / `FromTask`、`OnComplete`、`BackgroundThreadActionAsync` |
| UTIL-02 | `Tween` | `Tweening` / `PausableTweening` による 6 型の補間 |
| UTIL-03 | `StringUtil` | `<color>` / `<b>` / `<u>` タグ付与・除去と `StringBuilder` 拡張 |
| UTIL-04 | `ComponentUtil` | `GetOrAddComponent`、自身除外の子検索、親検索 |
| UTIL-05 | `VisualElement` | UXML パス指定読込・初期スタイル適用の UI Toolkit 基底 |
| UTIL-06 | `SymphonyTask` | 低割当 async、`WhenAll` / `WhenAny`、`Preserve`、`Forget`、相互変換、`SymphonyTaskCompletionSource` |

## APIリファレンス

:::details `SymphonyTask` / `Awaitable` / `Tween` / `StringUtil` / `ComponentUtil` / `VisualElement`
| API（`SymphonyTask`） | 戻り値 | 例外・注意 |
| --- | --- | --- |
| `Completed` / `FromResult<T>` / `FromException` / `FromCanceled` | `SymphonyTask` / `<T>` | 割当なし／例外・キャンセル通知 |
| `From`（`Task` / `UnityEngine.Awaitable`） | `SymphonyTask` / `<T>` | null で `ArgumentNullException` |
| `WhenAll` / `WhenAny` | `SymphonyTask` / `<int>` 等 | `WhenAny` の残りは自動停止しない |
| `Preserve()` / `Forget()` / `AsTask()` / `AsAwaitable()` | 各型 | `Preserve` で複数回 `await` 可 |
| `SymphonyTaskCompletionSource` | `bool`（`TrySet*`） | 最初の 1 回だけ `true` |

| メソッド（`Utility.Awaitable`） | 戻り値 | 例外・注意 |
| --- | --- | --- |
| `Completed` / `FromResult<T>` | `UnityEngine.Awaitable` / `<T>` | 毎回 1 回消費の新規インスタンス |
| `WhenAll` / `WhenAll<T>` | `UnityEngine.Awaitable` / `<T[]>` | 全要素消費後に先頭例外送出 |
| `WaitUntil` / `WaitWhile` | `UnityEngine.Awaitable` | null predicate で `ArgumentNullException` |
| `WithTimeout` / `WithTimeout<T>` | `UnityEngine.Awaitable` / `<T>` | 超過で `TimeoutException` |
| `AsTask` / `FromTask` / `OnComplete` | `Task` / `UnityEngine.Awaitable` | `FromTask` はメインスレッドへ復帰 |
| `BackgroundThreadActionAsync` | `UnityEngine.Awaitable` | 完了後にメインスレッド復帰（旧 `BackGroundThreadAction*` は非推奨） |

| メソッド（`Tween`） | 型制約・引数 | 説明 |
| --- | --- | --- |
| `Tweening<T>` | `where T : struct` | ポーズ非依存補間（`curve` / `token` 可） |
| `PausableTweening<T>` / `<T, TCategory>` | `where TCategory : IPausable` | 全体または指定カテゴリーのポーズ時間を除外して補間 |

| 型 | 主なメンバー |
| --- | --- |
| `StringUtil` | `AddRichTextColor` / `RemoveRichTextColor` / `AddRichTextBold` / `RemoveRichTextBold` / `AddRichTextUnderline` / `RemoveRichTextUnderline` / `AppendRichText*` |
| `ComponentUtil` | `GetOrAddComponent<T>` / `GetComponentInChildrenExcludeSelf<T>` / `GetComponentInParents<T>` / `GetComponentsInChildrenExcludeSelf<T>` / `GetComponentsInParents<T>` |
| `VisualElement` | コンストラクタ `(path, initializeType, loadType, startsImmediately)` / `InitializeAsync()` / `CreateAsync<T>()` |
:::

## うまくいかないとき

| 起きること | 対処 |
| --- | --- |
| `Awaitable` / `VisualElement` で `CS0104` | 先頭へ `using Awaitable = SymphonyFramework.Utility.Awaitable;` 等のエイリアスを追加 |
| `WhenAll` に同じ `Awaitable` を 2 回渡した | 毎回新しい `Awaitable` を生成する |
| `Tween` が動かず終わる | 対応 6 型（`int`, `float`, `Vector2`, `Vector3`, `Quaternion`, `Color`）で補間する |
| `Initialize_S` で派生フィールドが初期値 | `startsImmediately: false` と `CreateAsync` を使う |

## 守ること

- `Awaitable` は 1 回しか `await` せず、フィールドへ保持しない。
- `SymphonyTask` も複数箇所から待つ場合は `Preserve()` を使う。
- `SymphonyTaskCompletionSource` を別スレッドから完了させた場合、Unity API 前に `await UnityEngine.Awaitable.MainThreadAsync()` を挟む。

## 確かめ方

- Play Mode で `WithTimeout` や `Tween.Tweening` を動かし、キャンセル・破棄後に処理が残らないことを確認する。

## 関連

- [Fermata](./Fermata.md)
- [Manuscript](./Manuscript.md)
- [Deprecations.md](../Deprecations.md)
- [CHANGELOG.md](../../CHANGELOG.md)
