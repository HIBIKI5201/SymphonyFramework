# Debug

Game View の **HUD**、ファイル出力付き **Logger**、ID 単位の **StopWatch**、AI・外部自動化向けの読み取り専用 **McpTools** を提供します。

## 解決する課題と Before / After

開発用の `Debug.Log` や自前 FPS 表示が本番ビルドへ混入したり、Play Mode の状態を追うために毎回ブレイクポイントを張ったりする手間を無くします。`Debug` モジュールは **リリースビルドから開発用呼び出しを引数評価ごと自動除去** しつつ、開発中の可視化と自動検証を 1 つにまとめます。

:::tabs
:::tab After（Debug）
```csharp
using SymphonyFramework.Debugger;

// 1. リリースビルドで自動除去されるログ & 計測
Logger.LogDirectForDebug("Stage load started");
StopWatch.Start("StageLoad");
// 計測したい処理
StopWatch.Stop("StageLoad");

// 2. Game View 上の HUD（Shift + D + P で開閉）
HUD.AddText(() => $"FPS check / Pos: {transform.position:F1}");
```
:::tab Before（素の Debug.Log）
```csharp
// #if UNITY_EDITOR / #if DEVELOPMENT_BUILD を毎回書く必要がある
// ファイル保存・複数行整形・画面オーバーレイ表示は全部自前
Debug.Log($"Stage load: {sw.ElapsedMilliseconds}ms");
```
:::

- **すること**: FPS・メモリ・任意テキストの HUD 表示、複数行ログと `Log.txt` 出力、ID 単位計測、null 診断、MCP/自動化向け JSON 読み取り
- **しないこと**: リリースビルドでの HUD 表示、ログの外部送信、機密値の自動マスク

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | `SymphonyFramework.Debugger`、`SymphonyFramework.Editor.Debugger` |
| 主な公開型 | `HUD` / `Logger` / `StopWatch` / `LogKindEnum` / `McpTools` |
| HUD Shortcut | `Shift + D + P`（`Project Settings > SymphonyFramework` で変更可） |
| メニューパス | `Tools > SymphonyFramework > HUD > Show` / `Hide` |
| 出力先 | `<Project>/Library/SymphonyFramework/Cache/Log.txt` |

## クイックスタート

```csharp
using SymphonyFramework.Debugger;

Logger.LogDirect("初期化しました");

Logger.NewText("ロード結果");
Logger.AddText("Scene: Game");
Logger.AddText("Progress: 100%");
Logger.LogText();

StopWatch.Start("SceneLoad");
// 計測したい処理
StopWatch.Stop("SceneLoad");

if (_renderer.LogAndCheckComponentNull()) { return; }
```

![Game View 上に表示した Development HUD](../Images/debug/hud-overlay.png)

## 仕組みとフロー

```mermaid
flowchart LR
  Code["ゲームコード"] --> HUD["HUD (Game View 表示)"]
  Code --> Log["Logger (Console + Log.txt)"]
  Code --> SW["StopWatch (ID 単位計測)"]
  Editor["AI / 自動化 / Editor"] --> MCP["McpTools (読み取り専用 JSON)"]

  Cond["動作条件: Editor / DevBuild / SymphonyDebug"]
  Cond -.->|"有効時のみ残存"| HUD
  Cond -.->|"~ForDebug / StopWatch"| SW
```

1. **`HUD`、`~ForDebug` ログ、`StopWatch` は Editor / Development Build / `SymphonyDebug` 定義時だけ動作します。** 通常リリースビルドでは呼び出しごと除去されます。
2. **エラーログには `[SymphonyFramework v<版>]` が付与されます。**
3. **Editor 起動中の Framework ログは `Library/SymphonyFramework/Cache/Log.txt` に記録されます。**
4. **`McpTools` は読み取り専用で、常に有効な JSON 文字列を返します。**

## 使い分け

| 用途 | 使う手段 | 特徴 |
| --- | --- | --- |
| Game View への常時表示・一時通知 | `HUD.AddText` + `HUD.Show()` | FPS・現在状態の目視確認 |
| コンソール＋ログファイル記録 | `Logger.LogDirect` / `Logger.LogText` | `Log.txt` にも残る |
| 開発中だけ見たいログ | `Logger.LogDirectForDebug` / `LogTextForDebug` | リリースビルドでは引数評価ごと消滅 |
| 処理区間の計測 | `StopWatch.Start` / `StopWatch.Stop` | ID 単位の経過時間計測 |
| AI エージェント・自動化参照 | `McpTools.Get*Json()` | パース可能な JSON を常時返却 |

## 実践レシピ

### 動的 HUD テキストと一時メッセージの併用

```csharp
using System;
using SymphonyFramework.Debugger;
using UnityEngine;
using Logger = SymphonyFramework.Debugger.Logger; // UnityEngine.Logger との衝突回避

public sealed class PlayerDebugHud : MonoBehaviour
{
    private Func<string> _statusProvider;

    private void OnEnable()
    {
        _statusProvider = () => $"Player Pos: {transform.position:F1}";
        HUD.AddText(_statusProvider);
        HUD.Show();
        _ = HUD.AddText("Debug HUD Enabled", duration: 2.5f, color: Color.cyan);
    }

    private void OnDisable()
    {
        if (_statusProvider != null) { HUD.RemoveText(_statusProvider); }
    }

    public void DumpDebug() => Logger.LogDirect($"Current Position: {transform.position}");
}
```

### Editor・自動検証から状態 JSON と直近ログを取得する（`McpTools`）

```csharp
#if UNITY_EDITOR
using SymphonyFramework.Editor.Debugger;

public static class RuntimeSnapshotReader
{
    public static void PrintAllSnapshots()
    {
        UnityEngine.Debug.Log(McpTools.GetPartituraJson());
        UnityEngine.Debug.Log(McpTools.GetAttaccaJson());
        UnityEngine.Debug.Log(McpTools.GetManuscriptJson());
        UnityEngine.Debug.Log(McpTools.GetPauseJson());
        UnityEngine.Debug.Log(McpTools.GetLogFileJson(maxLines: 50));
    }
}
#endif
```

## 機能一覧

| ID | 機能 | 使う API | 結果 |
| --- | --- | --- | --- |
| DBG-01 | HUD の表示 | `HUD.Show` / `Hide`、`Shift + D + P` | FPS・メモリ・登録テキストを表示 |
| DBG-02 | HUD テキスト追加 | `HUD.AddText` / `RemoveText` | テキストを登録（`Hide` 後も維持） |
| DBG-03 | 1 行ログ | `Logger.LogDirect` | Console と Editor ログファイルへ出力 |
| DBG-04 | 複数行ログ | `NewText` / `AddText` / `LogText` | 溜めた行を 1 件として出力 |
| DBG-05 | 例外ログ | `Logger.LogException` | Console（スタック付）＋ファイル（1 行） |
| DBG-06 | null 診断 | `LogAndCheckComponentNull`（拡張） | null なら警告して `true` |
| DBG-07 | 処理時間計測 | `StopWatch.Start` / `Stop` | ID ごとの経過時間を出力 |
| DBG-08 | 状態読み取り | `McpTools` の各メソッド | 各モジュールの状態を JSON で返却 |
| DBG-09 | ログ読み取り | `McpTools.GetLogFileJson(lines)` | 直近 1〜1000 行を JSON で返却 |

## APIリファレンス

:::details `HUD` / `Logger` / `StopWatch` / `McpTools` 全メソッド一覧
| 型 | メンバー | 説明 |
| --- | --- | --- |
| `HUD` | `Show()` / `Hide()` | HUD の表示／非表示（Editor / Development Build のみ） |
| `HUD` | `AddText(Func<string>)` / `RemoveText(Func<string>)` | 0.1 秒ごとに更新される動的テキスト登録・解除 |
| `HUD` | `AddText(string, float duration = 3, Color = default, CancellationToken = default)` | 指定秒数だけ 1 行表示する `Awaitable` |
| `Logger` | `LogDirect` / `LogException` / `NewText` / `AddText` / `LogText` | Console + ファイル出力 |
| `Logger` | `*ForEditor` / `*ForDebug` | Editor 専用／開発ビルド専用ログ |
| `Logger` | `LogAndCheckComponentNull<T>(this T @object)` | null・破棄済みなら警告して `true` |
| `StopWatch` | `Start(string id, string text = "time is")` / `Stop(string id)` | ID 単位の計測とログ出力 |
| `LogKindEnum` | `Normal`, `Warning`, `Error` | ログ種別 |
| `McpTools` | `GetPartituraJson` / `GetAttaccaJson` / `GetManuscriptJson` / `GetPauseJson` / `GetLogFileJson(int maxLines = 200)` | 読み取り専用 JSON 文字列を返却 |
:::

> [!NOTE]
> `HUD` の `void` 戻り値 4 メソッドは `[Conditional]` 付きのため、`Action a = HUD.Show;` は `CS1618` になります。`() => HUD.Show()` のように書いてください。

## リリースビルドへ開発用ログを含める

`Build Profiles > Scripting Defines` に `SymphonyDebug`（定数 `Constant.DEBUG_SYMBOL`）を追加すると、通常ビルドでも開発用ログ・`StopWatch`・HUD が動作します。配布ビルドには入れないでください。

## うまくいかないとき

| 起きること | この機能の動き | 対処 |
| --- | --- | --- |
| HUD が出ない | `AddText` だけでは非表示。通常ビルドは非対応 | `Shift + D + P` / `Show()`、Player は Development Build |
| ファイルにスタックトレースが無い | `LogException` はファイルへ 1 行のみ記録 | スタックは Console を確認 |
| ログファイルが無い | `GetLogFileJson` が `exists: false` を返す | Editor でログ出力後に読む |

## 守ること

> [!CAUTION]
> **ログにパスワード・トークン・個人情報・セーブの機密値を出さないでください。** `McpTools` 経由で外部ツールにも同じ内容が渡ります。`Library/SymphonyFramework/Cache/` は版管理対象外です。

## Editor機能

| 機能 | 入口 | 内容 |
| --- | --- | --- |
| Debug HUD Shortcut | `Project Settings > SymphonyFramework > Debug HUD Shortcut` | Input Action 形式で Shortcut を変更 |
| Debug HUD パネル | `Window > SymphonyFramework > Symphony Administrator > Debug HUD` | 状態確認と Show / Hide |
| ログのファイル出力 | 自動（Editor 起動時） | `Library/SymphonyFramework/Cache/Log.txt` へ定期書込 |

![Play Mode 中の Symphony Administrator Debug HUD パネル](../Images/debug/admin-panel.png)

## 確かめ方

- Play Mode で `Shift + D + P` を押し、HUD が表示されることを確認する。
- `Log.txt` を開くか、`McpTools.GetLogFileJson(50)` で直近行を確認する。

## 関連

- [Partitura](./Partitura.md)
- [Attacca](./Attacca.md)
- [Manuscript](./Manuscript.md)
- [Fermata](./Fermata.md)
- [Deprecations.md](../Deprecations.md)
- [CHANGELOG.md](../../CHANGELOG.md)
