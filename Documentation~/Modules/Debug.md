# Debug

Game ViewのHUD、ログ、処理時間の計測、Runtime状態の読み取りを提供します。

## 目的と範囲

開発中に状態を見たり記録したりする道具を、利用側で作らずに使えるようにします。

- **すること**: FPS・メモリ・任意テキストのHUD表示、複数行ログとファイル出力、ID単位の処理時間計測、nullの診断、MCPや自動化スクリプト向けの状態の読み取り
- **しないこと**: リリースビルドでのHUD表示（Development Buildだけ）、ログの外部送信、ログの機密値の除去

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | `SymphonyFramework.Debugger`、`SymphonyFramework.Editor.Debugger` |
| 主な公開型 | `HUD` / `Logger` / `StopWatch` / `LogKindEnum` / `McpTools` |
| HUD Shortcut | `Shift + D + P`（`Project Settings > SymphonyFramework`で変更可能） |
| メニューパス | `Tools > SymphonyFramework > HUD > Show` / `Hide` |
| 出力先 | `<Project>/Library/SymphonyFramework/Cache/Log.txt`（`Logger`のファイル出力） |

## 仕組みの要点

1. **HUDはUnity Editor、Development Build、`SymphonyDebug`を定義したビルドでだけ動きます。** それ以外のPlayerにはHUDの実装を含めません。`Show`、`Hide`、`AddText(Func<string>)`、`RemoveText`は引数の評価ごと呼び出しが取り除かれ、一時表示の`AddText(string, ...)`は何もせず完了します。
2. **Frameworkのログはすべて`Logger`を通ります。** Consoleに出たFrameworkのログは、Editorでは`Log.txt`にも残ります。
3. **エラーログには`[SymphonyFramework v<版>]`が付きます。** 不具合の報告で、ログ1行から版が分かるようにするためです。通常ログと警告には付きません。
4. **開発用のログは、リリースビルドから呼び出しごと取り除かれます。** `~ForDebug`のログと`StopWatch`は、Editor、Development Build、`SymphonyDebug`シンボルを定義したビルドでだけ動きます。Frameworkの通常ログと使い方の警告もこの条件で出ます。エラー、例外、セーブデータの復元失敗の警告は、どのビルドでも出ます。
5. **`McpTools`は読み取り専用です。** 戻り値はいつも有効なJSON文字列で、Play Mode外や未初期化のときもその旨をJSONで返します。

## 使い分け

| 用途 | 使う手段 | 特徴 |
| --- | --- | --- |
| Game Viewへの常時表示・一時通知 | `HUD.AddText` + `HUD.Show()` | 人の目で確認したいFPS・現在状態向け |
| コンソール＋ログファイルへの記録 | `Logger.LogDirect` / `Logger.LogText` | Editor起動中の操作は `Log.txt` にも残る |
| 開発中だけ見たいログ | `Logger.LogDirectForDebug` / `Logger.LogTextForDebug` | リリースビルドでは引数の評価ごと消える |
| 処理区間の計測 | `StopWatch.Start` / `StopWatch.Stop` | ID単位の経過時間計測 |
| AIエージェント・Editorスクリプトからの参照 | `McpTools.Get*Json()` | パース可能なJSON文字列を常に返す |

## 機能一覧

| ID | 機能 | 使うAPI | 結果 |
| --- | --- | --- | --- |
| DBG-01 | HUDの表示 | `HUD.Show` / `Hide`、`Shift + D + P` | FPS、メモリ、登録したテキストをGame Viewへ重ねる |
| DBG-02 | HUDへのテキスト追加 | `HUD.AddText` / `RemoveText` | テキストを登録する。表示は切り替えない。`Hide`後も残る |
| DBG-03 | 1行ログ | `Logger.LogDirect` | ConsoleとEditorのファイルへ出す |
| DBG-04 | 複数行ログ | `NewText` / `AddText` / `LogText` | 溜めた行を1件として出す |
| DBG-05 | 例外ログ | `Logger.LogException` | Consoleへはスタックトレース付き、ファイルへは型名と理由を1行で出す |
| DBG-06 | nullの診断 | `LogAndCheckComponentNull`（拡張メソッド） | nullなら警告を出して`true`を返す |
| DBG-07 | 処理時間の計測 | `StopWatch.Start` / `Stop` | IDごとの経過時間を`Stop`でログへ出す |
| DBG-08 | 状態の読み取り | `McpTools`の各メソッド | Partitura、Attacca、Manuscript、Fermataなどの状態をJSONで返す |
| DBG-09 | ログファイルの読み取り | `McpTools.GetLogFileJson(lines)` | 書き込み待ちを出し切ってから、直近の行（既定200、1〜1000）をJSONで返す |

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

## 実践レシピ

### 動的HUDテキストと一時メッセージの併用

`HUD.AddText(Func<string>)` はHUD表示中に0.1秒ごとに文字列を更新するため、プレイヤー座標やフェーズ表示に向いています。一時的な通知には時間指定の `HUD.AddText(string, float, Color)` を使います。`UnityEngine.Logger` と名前が衝突するファイルでは `using Logger = SymphonyFramework.Debugger.Logger;` を付けます。

```csharp
using System;
using SymphonyFramework.Debugger;
using UnityEngine;
using Logger = SymphonyFramework.Debugger.Logger;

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
        if (_statusProvider != null)
        {
            HUD.RemoveText(_statusProvider);
        }
    }

    public void DumpDebug()
    {
        Logger.LogDirect($"Current Position: {transform.position}");
    }
}
```

### Editorからの自動検証で状態とログを回収する

Editorスクリプトやテスト・MCP経由の動的検証では、`McpTools` を使ってGUIを開かずにランタイム状態のスナップショットを取得できます。

```csharp
#if UNITY_EDITOR
using SymphonyFramework.Editor.Debugger;

public static class RuntimeSnapshotReader
{
    public static void PrintAllSnapshots()
    {
        string partituraJson = McpTools.GetPartituraJson();
        string attaccaJson = McpTools.GetAttaccaJson();
        string manuscriptJson = McpTools.GetManuscriptJson();
        string pauseJson = McpTools.GetPauseJson();
        string logJson = McpTools.GetLogFileJson(maxLines: 50);

        UnityEngine.Debug.Log(
            $"{partituraJson}\n{attaccaJson}\n{manuscriptJson}\n{pauseJson}\n{logJson}");
    }
}
#endif
```

## APIリファレンス

### HUD (`SymphonyFramework.Debugger.HUD`, `static class`)

| メソッド | 引数 | 戻り値 | 説明 |
| --- | --- | --- | --- |
| `Show` | なし | `void` | HUDを表示する（Editor / Development Buildのみ） |
| `Hide` | なし | `void` | HUDを非表示にする（登録したテキストは維持） |
| `AddText` | `Func<string> func` | `void` | 動的テキスト取得デリゲートを登録する |
| `RemoveText` | `Func<string> func` | `void` | 動的テキスト取得デリゲートを解除する。未初期化なら何もしない |
| `AddText` | `string text, float duration = 3, Color color = default, CancellationToken token = default` | `UnityEngine.Awaitable` | 指定秒数だけHUDに1行表示する |

戻り値が`void`の4つのメソッドは`[Conditional]`付きです。`Action show = HUD.Show;`のようにデリゲートへ変換するとコンパイルエラー（CS1618）になるため、`() => HUD.Show()`のように書きます。登録した処理は、表示中に0.1秒ごとに呼ばれます。登録や解除をした次のフレームでも呼ばれます。

### Logger / StopWatch / LogKindEnum (`SymphonyFramework.Debugger`)

| 型 | メンバー | 説明 |
| --- | --- | --- |
| `Logger` | `LogDirect(string text, LogKindEnum kind = LogKindEnum.Normal, UnityEngine.Object context = null)` | Console と Editor ログファイルへ1行出力 |
| `Logger` | `LogException(Exception exception, UnityEngine.Object context = null)` | 例外をConsole（スタックトレース付）とファイル（1行）へ記録 |
| `Logger` | `NewText(string text = null)` / `AddText(string text)` / `LogText(LogKindEnum kind = LogKindEnum.Normal, string text = null, bool clearText = true, UnityEngine.Object context = null)` | 複数行バッファを構築して一括出力 |
| `Logger` | `LogDirectForEditor` / `NewTextForEditor` / `AddTextForEditor` / `LogTextForEditor` | Editor実行専用のログ出力群 |
| `Logger` | `LogDirectForDebug` / `NewTextForDebug` / `AddTextForDebug` / `LogTextForDebug` | 開発環境（Editor / Development Build / `SymphonyDebug`定義）専用のログ出力群 |
| `Logger` | `LogAndCheckComponentNull<T>(this T @object)` | nullまたは破棄済みなら警告を出して `true` を返す |
| `StopWatch` | `Start(string id, string text = "time is")` / `Stop(string id)` | ID単位の計測開始・終了と経過ログ出力 |
| `LogKindEnum` | `Normal`, `Warning`, `Error` | ログ種別の指定 |

### McpTools (`SymphonyFramework.Editor.Debugger.McpTools`, `static class`)

| メソッド | 引数 | 戻り値 | 説明 |
| --- | --- | --- | --- |
| `GetPartituraJson` | なし | `string` | Partitura の登録一覧・参照件数・状態をJSONで返す |
| `GetAttaccaJson` | なし | `string` | Attacca の読み込み済み・読み込み中シーン一覧をJSONで返す |
| `GetManuscriptJson` | なし | `string` | Manuscript の初期化状態とセーブスロット状態をJSONで返す |
| `GetPauseJson` | なし | `string` | Fermata の全体・カテゴリー別ポーズ状態をJSONで返す |
| `GetLogFileJson` | `int maxLines = 200` | `string` | `Log.txt` の直近ログ（1〜1000行）をJSONで返す |

## リリースビルドへ開発用のログを含める

Development Buildにせずに開発用のログ、`StopWatch`、HUDを使いたいときは、`SymphonyDebug`をScripting Define Symbolsへ足します。Build Profileごとに切り替えるなら、`Build Profiles`で対象のプロファイルを選び、`Scripting Defines`へ足します。配布するビルドのプロファイルには入れません。

利用側でも同じ条件のメソッドを作れます。シンボル名は`Constant.DEBUG_SYMBOL`で参照できます。

```csharp
using System.Diagnostics;
using SymphonyFramework.Core;

public static class CheatCommands
{
    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional(Constant.DEBUG_SYMBOL)]
    public static void AddMoney(int amount)
    {
        // 開発環境でだけ呼び出しが残る処理
    }
}
```

## うまくいかないとき

| 起きること | この機能の動き | 対処 |
| --- | --- | --- |
| HUDが出ない | `AddText`だけでは表示しない。Development Buildでも`SymphonyDebug`を定義したビルドでもないと何もしない | `Shift + D + P`か`Show()`で表示する。Playerでは Development Build にする |
| `Destroy`済みのオブジェクトを診断した | `UnityEngine.Object`ならnullとして警告し`true`を返す | 意図どおり。Unityオブジェクト以外は通常の参照比較になる |
| ファイルにスタックトレースが無い | `LogException`はファイルへ1行だけ書く | スタックトレースはConsoleで見る |
| 起動直後のFrameworkのログがファイルに無い | Core層のログは、上位層の初期化前だとUnity標準の出力へ落ちる | Consoleで見る |
| ログファイルがまだ無い | `GetLogFileJson`が`exists: false`と空配列を返す。読めないときは`error`を含める | Editorでログが出た後に読む |

## 守ること

- ログにパスワード、トークン、個人情報、セーブデータの機密値を出さない。`McpTools`から外部の自動化へ同じ内容が渡る。
- `Library/SymphonyFramework/Cache/`は生成物である。`Library`とともに版管理の対象外にする。

## Editor機能

| 機能 | 入口 | 内容 |
| --- | --- | --- |
| Debug HUD Shortcut | `Project Settings > SymphonyFramework > Debug HUD Shortcut` | HUDのShortcutをInput SystemのInput Actionとして編集する。Gamepadなどの Binding も足せる |
| Debug HUD パネル | `Window > SymphonyFramework > Symphony Administrator > Debug HUD` | 初期化状態、利用できる環境か、表示中か、追加テキストの数を見て、表示・非表示を切り替える |
| ログのファイル出力 | 自動（Editorの起動時に始まる） | `<Project>/Library/SymphonyFramework/Cache/Log.txt`へ定期的にまとめて書く。UPM経由でもAssets直置きでも同じ場所 |

Debug HUDパネルはEdit Modeでは`-`を表示し、Show / Hideは押せません。通常ビルドの条件では`Available: False`になり、ボタンは無効です。

## 確かめ方

- Play Modeで`Shift + D + P`を押し、HUDが出ることを確かめる。
- ログは`Log.txt`を開くか、`McpTools.GetLogFileJson(50)`で直近の行を読む。
- 人が状態を確かめるときはSymphony Administrator、自動化から確かめるときは`McpTools`を使う。

## 関連

- [Partitura](./Partitura.md)
- [Attacca](./Attacca.md)
- [Manuscript](./Manuscript.md)
- [Fermata](./Fermata.md)
- [Deprecations.md](../Deprecations.md)
- [CHANGELOG.md](../../CHANGELOG.md)
