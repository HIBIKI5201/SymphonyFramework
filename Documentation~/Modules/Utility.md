# Utility

非同期処理、Tween、文字列、Component、VisualElementを補助するクラス群です。特定のサブシステムに依存せず、単体で使えます。

## 目的と範囲

Unity標準のAPIだけでは書き方が長くなる処理を、短く安全に書けるようにします。

- **すること**: 割り当てを抑えた非同期の戻り値`SymphonyTask`、`Awaitable`の合成・待機・`Task`との橋渡し・バックグラウンド実行、時間指定の値補間（Tween）、リッチテキストタグ操作、Componentの取得と追加、UI ToolkitのVisualElementの基底class
- **しないこと**: `Awaitable`の`WhenAny`（最初の1件を待つ場合は`SymphonyTask.WhenAny`を使う）、フレーム待ちや時間待ちの独自実装（`SymphonyTask`の中でもUnityの`Awaitable`を待つ）、ポーズへの追従（[Fermata](./Fermata.md)の待機APIを使う）

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | `SymphonyFramework.Utility` |
| 主な公開型 | `SymphonyTask` / `SymphonyTaskCompletionSource` / `Awaitable` / `Tween` / `StringUtil` / `ComponentUtil` / `VisualElement` |
| メニューパス | なし |
| 設定の保存先 | なし |

## 仕組みの要点

1. **`Awaitable` は1回消費が原則です。** `WhenAll` や `AsTask` は渡された `UnityEngine.Awaitable` の唯一のコンシューマーとして完了を回収するため、同じインスタンスを複数回 `await` してはいけません。
2. **UI Toolkit や Unity標準APIと同名の型を含みます。** `SymphonyFramework.Utility` の `Awaitable` と `VisualElement` をインポートしたファイルで Unity 側の型を使うときは、`using` エイリアスまたは完全修飾名 `UnityEngine.Awaitable` / `UnityEngine.UIElements.VisualElement` で書き分けます。
3. **`Tween` は通常版とポーズ連動版の両方を持ちます。** UIなどポーズ中も動かしたいアニメーションには `Tween.Tweening`、ゲームプレイ連動には `Tween.PausableTweening` を使います。
4. **`SymphonyTask` は値型で、状態を使い回します。** 中断せずに終わったasyncメソッドはメモリを割り当てず、中断したメソッドの状態は結果の回収後に次の呼び出しで再利用します。回収済みのタスクをもう一度 `await` すると、別の処理の結果を返さずに `InvalidOperationException` になります。

## 使い分け

| やりたいこと | 使う型・API | 別の選択肢との違い |
| --- | --- | --- |
| ポーズに関係ない非同期合成・タイムアウト | `Utility.Awaitable` (`WhenAll`, `WithTimeout`, `WaitUntil`) | ポーズ時間を除いて待つ場合は `Fermata.WaitForSecondsAsync` を使う |
| 毎フレーム呼ぶなど、割り当てを抑えたい非同期メソッド | 戻り値を `SymphonyTask` / `SymphonyTask<T>` にする | 1回待つだけの処理なら `UnityEngine.Awaitable` のままでよい |
| 1つの処理を複数箇所から待つ、結果を保存する | `SymphonyTask.Preserve()` | `UnityEngine.Awaitable` は1回しか待てない |
| 最初に終わった処理だけを待つ | `SymphonyTask.WhenAny` | `Utility.Awaitable` には無い |
| コールバックやイベントを待つ | `SymphonyTaskCompletionSource` | `AwaitableCompletionSource` と違い、複数箇所から待てる |
| 待たずに実行し、失敗だけは見落とさない | `SymphonyTask.Forget()` | `async void` と違い、キャンセルをエラーとして出さない |
| `Task` ライブラリとの変換 | `Awaitable.AsTask` / `Awaitable.FromTask` | `FromTask` は待機終了後にメインスレッドへ戻す |
| ポーズ中も動くUIアニメーション | `Tween.Tweening<T>` | ポーズ時に止める場合は `Tween.PausableTweening` を使う |
| UXML不要でコード主導のVisualElement | `Utility.VisualElement` 継承 | 静的レイアウトやAddressablesのUXML自動読み込みに対応 |

## 機能一覧

| ID | 型 | 機能 |
| --- | --- | --- |
| UTIL-01 | `Awaitable` | 完了済み生成（`Completed` / `FromResult`）、`WhenAll`、条件待機（`WaitUntil` / `WaitWhile`）、`WithTimeout`、`Task` 変換（`AsTask` / `FromTask`）、`OnComplete`、バックグラウンド実行 |
| UTIL-02 | `Tween` | `Tweening` / `PausableTweening` により `int`, `float`, `Vector2`, `Vector3`, `Quaternion`, `Color` を毎フレーム補間する |
| UTIL-03 | `StringUtil` | リッチテキストの `<color>` / `<b>` / `<u>` タグの挿入・削除拡張メソッドと、`StringBuilder` へ直接追加する拡張メソッド |
| UTIL-04 | `ComponentUtil` | `GetOrAddComponent`、`GetComponentInChildrenExcludeSelf`、`GetComponentInParents` と、全件をListへ集める `GetComponentsInChildrenExcludeSelf`、`GetComponentsInParents` 拡張メソッド |
| UTIL-05 | `VisualElement` | UXMLテンプレートをパス指定で非同期読込・初期化するUI Toolkit基底class |
| UTIL-06 | `SymphonyTask` | asyncメソッドの戻り値、`WhenAll` / `WhenAny`、共有（`Preserve`）、待たない実行（`Forget`）、`Task` と `UnityEngine.Awaitable` との相互変換、手動の完了（`SymphonyTaskCompletionSource`） |

## クイックスタート

`using SymphonyFramework.Utility;` を書いたファイルで `UnityEngine` と型名が重なる場合は、先頭でエイリアスを定義しておくと安全です。

```csharp
using System;
using System.Threading;
using SymphonyFramework.Utility;
using UnityEngine;
using Awaitable = SymphonyFramework.Utility.Awaitable;

public sealed class StartupSequence : MonoBehaviour
{
    private async UnityEngine.Awaitable Start()
    {
        // 条件成立とタイムアウトを組み合わせる
        await Awaitable.WithTimeout(
            ct => Awaitable.WaitUntil(() => Time.timeSinceLevelLoad > 0.5f, ct),
            TimeSpan.FromSeconds(5),
            destroyCancellationToken);

        // 複数の非同期処理を並列完了まで待つ
        await Awaitable.WhenAll(
            Tween.Tweening(0f, v => Debug.Log(v), 1f, 0.3f, token: destroyCancellationToken),
            UnityEngine.Awaitable.WaitForSecondsAsync(0.2f, destroyCancellationToken));
    }
}
```

## 実践レシピ

### `WithTimeout` で協調的キャンセルを効かせる

`Awaitable.WithTimeout` は渡されたファクトリへリンク済みの `CancellationToken` を渡します。処理内でその `ct` を下位の `Awaitable` へ引き渡すことで、タイムアウト時に `TimeoutException` へ変換され、呼び出し側の `token` が発火したときはキャンセルが優先されます。

```csharp
using System;
using System.Threading;
using SymphonyFramework.Utility;
using Awaitable = SymphonyFramework.Utility.Awaitable;

public sealed class TimeoutLoader
{
    public async UnityEngine.Awaitable<string> FetchWithLimitAsync(CancellationToken token)
    {
        try
        {
            return await Awaitable.WithTimeout(
                async ct =>
                {
                    await UnityEngine.Awaitable.WaitForSecondsAsync(0.1f, ct);
                    return "ok";
                },
                TimeSpan.FromSeconds(3),
                token);
        }
        catch (TimeoutException)
        {
            return "timeout";
        }
    }
}
```

### `SymphonyTask` で先に終わった方を待つ

入力か時間切れの、先に起きた方で続けます。残った側は自動では止まらないため、共通のトークンをキャンセルして片付けます。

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

`SymphonyFramework.Utility.VisualElement` を継承し、`UXML` パスと `InitializeTypeEnum`・`LoadTypeEnum` を基底コンストラクタへ渡すと、レイアウト属性（絶対配置・全面展開・クリック透過など）の適用とUXML展開を一貫して行えます。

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

`Resources` のように同期で読める方式では、派生型のコンストラクタ本体より先に `Initialize_S` が呼ばれます。コンストラクタ本体で用意した値を使う場合は、`startsImmediately` に `false` を渡して開始を遅らせ、`CreateAsync` で生成します。

```csharp
using SymphonyFramework.Utility;
using UnityEngine.UIElements;

public sealed class ScoreElement : SymphonyFramework.Utility.VisualElement
{
    private readonly string _title;

    public ScoreElement() : base("UI/Score", InitializeTypeEnum.All, LoadTypeEnum.Resources, startsImmediately: false)
    {
        _title = "SCORE";
    }

    protected override UnityEngine.Awaitable Initialize_S(UnityEngine.UIElements.VisualElement root)
    {
        root.Q<Label>("title").text = _title;
        return Awaitable.Completed();
    }
}

// 利用側: 初期化が終わった要素だけを画面へ足す
// ScoreElement score = await SymphonyFramework.Utility.VisualElement.CreateAsync<ScoreElement>();
```

### Component検索とリッチテキスト整形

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

        // 自身に付いたコンポーネントを除外して子階層を検索
        transform.GetComponentsInChildrenExcludeSelf(_childColliders);

        string alert = "Warning".AddRichTextColor(Color.yellow).AddRichTextBold();
        Debug.Log($"{alert} (colliders: {_childColliders.Count})");
    }
}
```

## APIリファレンス

### SymphonyTask (`SymphonyFramework.Utility`, `readonly struct`)

| API | 引数・型引数 | 戻り値 | 例外と注意 |
| --- | --- | --- | --- |
| `Completed` / `FromResult<T>` | `(T result)` | `SymphonyTask` / `<T>` | 割り当て無し。何度でも待てる |
| `FromException` / `FromCanceled` | `Exception` / `CancellationToken token = default` | `SymphonyTask` / `<T>` | 待った側へ例外で通知する |
| `From` | `Task` / `Task<T>` / `UnityEngine.Awaitable` / `<T>` | `SymphonyTask` / `<T>` | nullで `ArgumentNullException` |
| `WhenAll` / `WhenAll<T>` | `params SymphonyTask[]` / `<T>[]` | `SymphonyTask` / `<T[]>` | 全件の終了後に先頭の通常例外→キャンセルの順で送出 |
| `WhenAny` / `WhenAny<T>` | `params SymphonyTask[]` / `<T>[]` | `SymphonyTask<int>` / `<(int Index, T Result)>` | 空配列で `ArgumentException`。残りは止まらず、残りの失敗はConsoleへ出る |
| `IsCompleted` | なし | `bool` | 回収済みのタスクでは `InvalidOperationException` |
| `Preserve` | なし | 同じ型 | 何度でも、何箇所からでも待てるタスクを返す |
| `Forget` | なし | `void` | 失敗をConsoleへ出し、キャンセルは無視する |
| `AsTask` / `AsAwaitable` | なし | `Task` / `UnityEngine.Awaitable`（結果付きも可） | 元のタスクを消費する |
| `SymphonyTask<T>.WithoutResult` | なし | `SymphonyTask` | 結果を捨てる。型の違うタスクをまとめて待つときに使う |
| `SymphonyTaskCompletionSource` の `TrySetResult` / `TrySetException` / `TrySetCanceled` | 結果 / `Exception` / `CancellationToken token = default` | `bool` | 最初の1回だけtrue |

### Awaitable (`SymphonyFramework.Utility.Awaitable`, `static class`)

| メソッド | 引数 | 戻り値 | 主な例外・注意 |
| --- | --- | --- | --- |
| `Completed` / `FromResult<T>` | `(T result)` | `UnityEngine.Awaitable` / `<T>` | 呼び出しごとに新しい1回消費可能な完了インスタンスを生成 |
| `WhenAll` / `WhenAll<T>` | `params UnityEngine.Awaitable[]` / `<T>[]` | `UnityEngine.Awaitable` / `<T[]>` | 配列や要素nullで `ArgumentNullException`。全要素を消費後に先頭の通常例外→キャンセルの順で送出 |
| `WaitUntil` / `WaitWhile` | `Func<bool> predicate, CancellationToken token = default` | `UnityEngine.Awaitable` | `predicate` nullで `ArgumentNullException` |
| `WithTimeout` / `WithTimeout<T>` | `Func<CancellationToken, UnityEngine.Awaitable>` / `<T>`, `TimeSpan timeout, CancellationToken token = default` | `UnityEngine.Awaitable` / `<T>` | タイムアウト超過で `TimeoutException`。負の不正値で `ArgumentOutOfRangeException` |
| `AsTask` / `AsTask<T>` | `UnityEngine.Awaitable` / `<T>`, `CancellationToken token = default` | `Task` / `Task<T>` | nullで `ArgumentNullException`。`token` は返却 `Task` の待機だけを中止 |
| `FromTask` / `FromTask<T>` | `Task` / `Task<T>`, `CancellationToken token = default` | `UnityEngine.Awaitable` / `<T>` | nullで `ArgumentNullException`。再開時はメインスレッドへ戻る |
| `OnComplete` | `this UnityEngine.Awaitable, Action action, CancellationToken token = default` | `UnityEngine.Awaitable` | 完了後に `action` を実行（キャンセル時はスキップ） |
| `BackgroundThreadActionAsync` | `Action action, CancellationToken token = default` / `Action<CancellationToken> action, CancellationToken token` | `UnityEngine.Awaitable` | バックグラウンドスレッドで実行後にメインスレッドへ復帰（nullで `ArgumentNullException`）。始まった処理を途中で止める場合は、トークンを受け取る版の中で確認する |
| `BackGroundThreadAction` / `BackGroundThreadActionAsync` | `Action action` | `void` / `UnityEngine.Awaitable` | 非推奨。`BackgroundThreadActionAsync` を使う |

### Tween (`SymphonyFramework.Utility.Tween`, `static class`)

| メソッド | 型制約・引数 | 戻り値 | 説明 |
| --- | --- | --- | --- |
| `Tweening<T>` | `where T : struct` / `(T s, Action<T> action, T e, float d, AnimationCurve curve = null, CancellationToken token = default)` | `UnityEngine.Awaitable` | ポーズに依存せず `d` 秒かけて `s` から `e` へ補間。`curve` の値は `s` から `e` までの割合として扱い、0〜1の外の値も反映する。`d` が0以下なら `e` を1回通知して終わる |
| `PausableTweening<T>` | 同上 | `UnityEngine.Awaitable` | いずれかのカテゴリーがポーズ中の時間を除外して補間 |
| `PausableTweening<T, TCategory>` | `where T : struct where TCategory : IPausable` | `UnityEngine.Awaitable` | 指定カテゴリー `TCategory` がポーズ中の時間を除外して補間 |

### StringUtil / ComponentUtil / VisualElement (`SymphonyFramework.Utility`)

| 型 | メンバー | 説明 |
| --- | --- | --- |
| `StringUtil` | `AddRichTextColor(Color)` / `RemoveRichTextColor()` | `<color=#RRGGBB>` タグの付与・除去 |
| `StringUtil` | `AddRichTextBold()` / `RemoveRichTextBold()` | `<b>` タグの付与・除去 |
| `StringUtil` | `AddRichTextUnderline()` / `RemoveRichTextUnderline()` | `<u>` タグの付与・除去 |
| `StringUtil` | `AppendRichTextColor(this StringBuilder, string, Color)` / `AppendRichTextBold(this StringBuilder, string)` / `AppendRichTextUnderline(this StringBuilder, string)` | タグで囲んだ文字列を、途中の文字列を作らずに追加 |
| `ComponentUtil` | `GetOrAddComponent<T>(this GameObject)` | 既存Componentを返すか無ければ `AddComponent<T>()` |
| `ComponentUtil` | `GetComponentInChildrenExcludeSelf<T>(this Transform, bool includeInactive = false)` | 自身を除外して子階層から最初の1件を取得。無ければ `null` |
| `ComponentUtil` | `GetComponentInParents<T>(this Transform)` | 自身を除外して最も近い親から1件を取得。無ければ `null` |
| `ComponentUtil` | `GetComponentsInChildrenExcludeSelf<T>(this Transform, List<T> results, bool includeInactive = false)` | 自身を除外して子階層の全件を `results` へ集める |
| `ComponentUtil` | `GetComponentsInParents<T>(this Transform, List<T> results)` | 自身を除外して全ての親から、近い順に `results` へ集める |
| `VisualElement` | コンストラクタ `(string path, InitializeTypeEnum initializeType = InitializeTypeEnum.All, LoadTypeEnum loadType = LoadTypeEnum.Addressable)` | UXML非同期ロード（`InitializeTask`）と初期スタイル適用。`InitializeTypeEnum` (`None`, `Absolute`, `FullRangth`, `PickModeIgnore`, `All`) / `LoadTypeEnum` (`Resources`, `Addressable`, `AssetDataBase`)。AddressablesのUXMLは展開後に解放する |
| `VisualElement` | `protected` コンストラクタ `(string path, InitializeTypeEnum, LoadTypeEnum, bool startsImmediately)` | `false` で、初期化の開始を `InitializeAsync` まで遅らせる |
| `VisualElement` | `InitializeAsync()` / `static CreateAsync<T>()` | 初期化を始めて待つ（開始済みなら同じ `Task`） / 生成して初期化が終わった要素を返す |

## うまくいかないとき

| 起きること | この機能の動き | 対処 |
| --- | --- | --- |
| `Awaitable` や `VisualElement` で曖昧参照エラーが出る | `UnityEngine.Awaitable` / `UnityEngine.UIElements.VisualElement` と同名 | ファイル先頭に `using Awaitable = SymphonyFramework.Utility.Awaitable;` などのエイリアスを書く |
| `WhenAll` に同じ `Awaitable` を2回渡したら止まる | `UnityEngine.Awaitable` は1回しか `await` できない | 各処理を毎回新しい `Awaitable` として生成して渡す |
| `Tween` が何も動かさずに終わる | 対応する型は `int` / `float` / `Vector2` / `Vector3` / `Quaternion` / `Color` だけで、他の型は開発環境のログを残して終わる | 対応する型で補間し、`action` の中で変換する |
| `Initialize_S` の中で、派生型のフィールドがまだ初期値になっている | 同期で読める方式では、派生型のコンストラクタ本体より先に `Initialize_S` が呼ばれる | `startsImmediately: false` で生成し、`CreateAsync` か `InitializeAsync` を使う |

## 守ること

- **`Awaitable`は1回しか`await`できず、保存も共有もできない。** フィールドへ持たず、その場で待つ。複数の待機は`Awaitable.WhenAll`、`Task`と混ぜる場合は`Awaitable.AsTask`を使う。
- **`SymphonyTask`も1回だけ`await`する。** フィールドへ持つ、または複数箇所から待つ場合は`Preserve()`の戻り値を使う。
- `SymphonyTaskCompletionSource`を待つ処理は、完了させたスレッドでそのまま続く。別スレッドから完了させる場合は、Unity APIへ触れる前に`await UnityEngine.Awaitable.MainThreadAsync()`を挟む。
- 同期で終わる`Awaitable`を返す場合は`Awaitable.Completed()`と`Awaitable.FromResult(value)`を返し、`null`を返さない。
- `ComponentUtil.GetComponentInChildrenExcludeSelf`は、既定では非アクティブな子を探さない。含める場合だけ`includeInactive: true`を指定する。

## 確かめ方

- Play Modeで `WithTimeout` や `Tween.Tweening` を動かし、キャンセルや破棄時に残存処理が動かないことを確認する。

## 関連

- [Fermata](./Fermata.md) — ポーズ対応の待機API
- [Manuscript](./Manuscript.md) — 独自ローダーが返す`Awaitable`
- [Deprecations.md](../Deprecations.md)
- [CHANGELOG.md](../../CHANGELOG.md)
