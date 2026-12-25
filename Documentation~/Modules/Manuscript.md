# Manuscript

セーブデータの型ごとにインスタンスをキャッシュし、読み込み・保存・削除を行います。保存形式と保存先は設定で差し替えられます。名前は音楽の「自筆譜」。演奏の元になる譜面のように、ゲームの状態を読み書きする場所です。

## 目的と範囲

セーブ処理のキャッシュ管理とI/Oの契約を統一し、ゲーム固有のデータ構造や保存先の変更に強くします。

- **すること**: 型ごとのインスタンスキャッシュ、非同期の読み込み・保存・削除、ローダー（保存形式と保存先）の差し替え、保存日時の記録
- **しないこと**: データの暗号化、クラウド同期、スロット番号による複数データの管理（必要な場合は`LoaderStrategy`やデータ設計側で扱う）

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | `SymphonyFramework.ManuscriptModule` |
| 主な公開型 | `Manuscript` / `Content` / `LoadResult<T>` / `LoadStatusEnum` / `LoaderStrategy` / `PlayerPrefsLoaderStrategy` / `FileLoaderStrategy` / `EntryInfo` / `OperationEnum` / `OperationException` |
| メニューパス | `Project Settings > SymphonyFramework > Manuscript`、`Window > SymphonyFramework > Symphony Administrator` の `Manuscript` パネル |
| 設定の保存先 | `Assets/Settings/SymphonyFramework/SaveDataConfig.asset`（7.5以前から使うプロジェクトでは `Assets/Resources/SymphonyFramework/`） |

## 仕組みの要点

1. **データは型ごとに1つのインスタンスとしてキャッシュされます。** `LoadAsync<T>()`が返すインスタンスを編集し、`SaveAsync<T>()`でそのまま保存します。
2. **初回は必ず`await Manuscript.LoadAsync<T>()`で読みます。** `Get<T>()`は読み込み済みの値だけを返します。非同期で読むローダーを同期で待つと完了できなくなるためです。
3. **保存先はローダーで決まります。** 既定は`JsonUtility`によるJSONをPlayerPrefsへ保存します。ファイルへ保存する場合は、Project Settingsで同梱のファイル用ローダーを選びます。クラウドなどへ保存する場合は`LoaderStrategy`を継承します。
4. **同じ型への操作は1つずつ順番に実行されます。** 読み込み中の`SaveAsync<T>()`は読み込みの後に始まります。同時の`LoadAsync<T>()`は1回の読み込みを共有し、トークンによる中断は呼び出しごとに独立します。
5. **読み直すとインスタンスが差し替わります。** `LoadAsync<T>()`と`DeleteAsync<T>()`は新しいインスタンスを作り、前のインスタンスを`Dispose()`します。読み直した後は、戻り値か`Get<T>()`で取り直してください。

## 使い分け

| 要件 | 選ぶ手段 | 備考 |
| --- | --- | --- |
| 単純なデータ・標準設定のまま手早く始める | 既定の`JsonUtilityLoaderStrategy`（設定変更不要） | Unity標準`[Serializable]`規則に従う |
| Dictionary等を含むJSON変換をしたい | Project Settingsで`NewtonsoftLoaderStrategy`を選択 | PlayerPrefs保存のままJSON形式だけ変更 |
| ローカルファイルへ保存する | Project Settingsで`JsonUtilityFileLoaderStrategy`か`NewtonsoftFileLoaderStrategy`を選択 | 途中で終了しても直前の保存値が残る。PlayerPrefsの保存値は引き継がない |
| 暗号化・クラウド連携・独自の形式 | `LoaderStrategy`（または`FileLoaderStrategy`、`PlayerPrefsLoaderStrategy`）を継承 | Project Settingsの`Loader`選択肢に自動で並ぶ |

## 機能一覧

| ID | 機能 | 使うAPI | 結果 |
| --- | --- | --- | --- |
| SAVE-01 | 読み込み | `Manuscript.LoadAsync<T>()` | 保存先から読み、キャッシュしたインスタンスを返す |
| SAVE-02 | 取得 | `Manuscript.Get<T>()` / `IsLoaded<T>()` | 読み込み済みのインスタンスを返す・読み込み済みか調べる |
| SAVE-03 | 保存 | `Manuscript.SaveAsync<T>()` | キャッシュしたインスタンスを保存先へ書く |
| SAVE-04 | 削除 | `Manuscript.DeleteAsync<T>()` | 保存値を消し、キャッシュを既定値へ戻す |
| SAVE-05 | 存在確認 | `Manuscript.Exists<T>()` | 保存先にデータがあるか調べる |
| SAVE-06 | キャッシュの一覧 | `Manuscript.GetEntries()` | 型名の昇順に並んだ`EntryInfo`のスナップショット。未初期化なら他のAPIと同じく`NotInitializedException` |
| SAVE-07 | 保存先の差し替え | `LoaderStrategy`（利用側が継承） | Project Settingsの選択肢へ自動で並ぶ |
| SAVE-08 | 読み込みの経路の確認 | `Manuscript.LoadWithResultAsync<T>()` | 内容と一緒に、保存値を読めたか、控えから復元したか、壊れていたかを返す |
| SAVE-09 | ファイルへの保存 | `FileLoaderStrategy` | 一時ファイルへ書き終えてから本体と置き換え、前の本体を控えとして残す |

各APIには`Type`を受け取る版もあります。

## クイックスタート

```csharp
using System;
using SymphonyFramework.ManuscriptModule;

[Serializable]
public sealed class PlayerData : Content
{
    public int Level = 1;
    public int Gold;
}
```

```csharp
PlayerData data = await Manuscript.LoadAsync<PlayerData>();
data.Gold += 100;
await Manuscript.SaveAsync<PlayerData>();

if (Manuscript.IsLoaded<PlayerData>())
{
    PlayerData cached = Manuscript.Get<PlayerData>();
}
```

## 実践レシピ

### 壊れたセーブデータをプレイヤーへ知らせる

`LoadAsync<T>()`は、保存値が壊れていても既定値で完了します。初めて遊ぶ場合と区別したいときは`LoadWithResultAsync<T>()`を使います。

```csharp
using SymphonyFramework.ManuscriptModule;

LoadResult<PlayerData> result = await Manuscript.LoadWithResultAsync<PlayerData>(destroyCancellationToken);

if (result.Status == LoadStatusEnum.RecoveredFromBackup)
{
    ShowMessage("1つ前のセーブデータから復元しました。");
}
else if (result.Status == LoadStatusEnum.Corrupted)
{
    ShowMessage("セーブデータを読めないため、最初から始めます。");
}

PlayerData data = result.Data;
```

壊れた値は、次の保存で失われないように退避されます。

| ローダー | 退避先 | 控え |
| --- | --- | --- |
| PlayerPrefs用 | `<型の完全名>.corrupted`キーへ複製する | なし |
| ファイル用 | `<型の完全名>.json.corrupted`へ移す | `<型の完全名>.json.bak`（1つ前の保存値） |
| 独自の`LoaderStrategy` | `SetAsideCorruptedAsync`をoverrideした場合だけ退避する | `LoadBackupJsonAsync`をoverrideした場合だけ読む |

### ファイルへ保存する

`Project Settings > SymphonyFramework > Manuscript`の`Loader`で`JsonUtilityFileLoaderStrategy`か`NewtonsoftFileLoaderStrategy`を選びます。コードの変更は要りません。保存先は`Application.persistentDataPath`の`Manuscript`フォルダです。

保存先のフォルダやJSONの変換を変える場合は`FileLoaderStrategy`を継承します。`[Serializable]`を付けると`Loader`の選択肢へ並びます。

```csharp
using System;
using System.IO;
using SymphonyFramework.ManuscriptModule;
using UnityEngine;

[Serializable]
public sealed class ProfileFileLoaderStrategy : FileLoaderStrategy
{
    protected override string ResolveDirectoryPath() =>
        Path.Combine(Application.persistentDataPath, "Profiles");

    protected override string SerializeToJson(Type dataType, Content data) =>
        JsonUtility.ToJson(data);

    protected override void OverwriteFromJson(Type dataType, string json, Content data) =>
        JsonUtility.FromJsonOverwrite(json, data);
}
```

### 保存失敗時にローダー文脈を調べて通知する

`OperationException`は失敗した操作種別・型・ローダー型を保持しています。

```csharp
using SymphonyFramework.ManuscriptModule;
using UnityEngine;

try
{
    await Manuscript.SaveAsync<PlayerData>(destroyCancellationToken);
}
catch (OperationException error)
{
    Debug.LogError(
        $"操作 {error.Operation} 失敗 ({error.DataType.Name}, Loader: {error.LoaderType.Name}): {error.InnerException?.Message}");
}
```

## APIリファレンス

### `Manuscript`（static）

| メソッド | 戻り値 | 説明 |
| --- | --- | --- |
| `LoadAsync<T>(CancellationToken = default)` / `(Type, CancellationToken = default)` | `Awaitable<T>` / `Awaitable` | 保存先から読み込みキャッシュへ格納（未保存時は既定状態で生成） |
| `LoadWithResultAsync<T>(CancellationToken = default)` / `(Type, CancellationToken = default)` | `Awaitable<LoadResult<T>>` / `Awaitable<LoadResult<Content>>` | `LoadAsync`と同じ読み込みを行い、内容と読み込みの経路を返す |
| `Get<T>()` / `Get(Type)` | `T` / `Content` | 読み込み済みキャッシュを取得。未読み込みなら`InvalidOperationException` |
| `SaveAsync<T>(CancellationToken = default)` / `(Type, CancellationToken = default)` | `Awaitable` | キャッシュ内容を保存先へ書き込む |
| `DeleteAsync<T>(CancellationToken = default)` / `(Type, CancellationToken = default)` | `Awaitable` | 保存値を削除しキャッシュを既定値へ戻す |
| `Exists<T>()` / `Exists(Type)` | `bool` | 保存先に永続化データが存在するか確認 |
| `IsLoaded<T>()` / `IsLoaded(Type)` | `bool` | メモリキャッシュが読み込み済みか確認 |
| `GetEntries()` | `IReadOnlyList<EntryInfo>` | 追跡中の全セーブデータスナップショットを取得 |

### 継承クラス・構造体・列挙型・例外

| 型 | 種別 | 主なメンバー / 説明 |
| --- | --- | --- |
| `Content` | `abstract class : IDisposable` | `public string SaveDate`（自動更新）、`virtual void Dispose()` |
| `LoaderStrategy` | `abstract class` | 必須: `ExistsCore`, `LoadJsonAsync`, `SaveJsonAsync`, `DeleteCoreAsync`, `SerializeToJson`, `OverwriteFromJson`。任意: `LoadBackupJsonAsync`, `SetAsideCorruptedAsync` |
| `PlayerPrefsLoaderStrategy` | `abstract class : LoaderStrategy` | PlayerPrefs I/O実装済み。`SerializeToJson` / `OverwriteFromJson`のみ実装すればよい中間基底 |
| `FileLoaderStrategy` | `abstract class : LoaderStrategy` | ファイルI/O実装済み。`SerializeToJson` / `OverwriteFromJson`を実装する。保存先は`ResolveDirectoryPath`で変えられる |
| `LoadResult<T>` | `readonly struct` | `T Data`（nullにならない）, `LoadStatusEnum Status` |
| `LoadStatusEnum` | `enum` | `Loaded`（保存値を復元）, `CreatedDefault`（保存値なし）, `RecoveredFromBackup`（控えから復元）, `Corrupted`（復元できず既定値） |
| `EntryInfo` | `readonly struct` | `Type DataType`, `Content Data`, `bool IsLoaded`, `string SaveDate` |
| `OperationEnum` | `enum` | `Exists`, `Load`, `Save`, `Delete` |
| `OperationException` | `Exception` | `OperationEnum Operation`, `Type DataType`, `Type LoaderType` |

## うまくいかないとき

| 起きること | この機能の動き | 対処 |
| --- | --- | --- |
| 未読み込みの型を`Get<T>()`した | `InvalidOperationException`を投げる | 先に`await Manuscript.LoadAsync<T>()`を呼ぶ。分からないときは`IsLoaded<T>()`で調べる |
| 初期化前に呼んだ（`GetEntries()`を含む） | `NotInitializedException`を投げる | 呼び出しを初期化後へ移す。Play前にも動く表示（Editorの拡張など）は例外を受け取り、未初期化として表示する |
| 保存先で失敗した | `OperationException`を投げる | `Operation`、`DataType`、`LoaderType`、`InnerException`で、どの操作・型・ローダーで失敗したかを見る |
| 保存値が壊れていた | 警告を出し、控えがあれば復元し、無ければ既定値で完了する。壊れた値は退避する | `LoadWithResultAsync<T>()`の`Status`で区別する |
| 読み直した後、前に取得したインスタンスの値が変わらない | 読み直しは新しいインスタンスへ差し替える | `LoadAsync<T>()`の戻り値か`Get<T>()`で取り直す |
| 読み込み中にローダーの設定を変えた | `InvalidOperationException`を投げ、古い設定の結果を反映しない | もう一度読み込む |
| 処理をキャンセルした | `OperationCanceledException`のまま伝える | 呼び出し側で捕捉する |
| ローダーが未設定 | 警告を出し、既定の`JsonUtility`ローダーを使う | Project SettingsのManuscriptでローダーを選ぶ |

## 守ること

- 保存型は`Content`を継承した、引数なしコンストラクタを持つ具象classにする。
- `Manuscript`がキャッシュするインスタンスを編集する。別のインスタンスを作って二重に管理しない。
- **`Data != null`を「読み込み済み」の判定に使わない。** キャッシュは初回アクセス時に既定値で作られる。読み込み済みかは`EntryInfo.IsLoaded`で調べる。
- 独自ローダーの`LoadJsonAsync`／`SaveJsonAsync`／`DeleteCoreAsync`は`UnityEngine.Awaitable`を返す。同期で終わる場合は`SymphonyFramework.Utility.Awaitable.Completed()`と`FromResult(json)`を返し、`null`を返さない。
- 独自ローダーの中から、同じ型の`Manuscript`の操作を待たない。順番待ちが終わらなくなる。
- 保存されるJSONは、EditorとDevelopment Buildだけ整形される。整形の有無に依存した処理を書かない。
- 独自ローダーの設定ScriptableObjectを手で作らない。Project Settingsの選択肢へ自動で並ぶ。
- 旧`SaveDataRegistry`は3.0.0で削除した。`Manuscript`（6.x までの`SaveStore`）を使う。

## Editor機能

### Manuscript設定

**入口**: `Project Settings > SymphonyFramework > Manuscript`

| 項目 | 内容 |
| --- | --- |
| Loader | `LoaderStrategy`を継承したローダー。`[SerializeReference]`で選ぶ |
| Current Loader Type | 今のローダーの型名（読み取り専用） |
| Managed Save Data Types | Manuscriptパネルへ表示する型のチェックボックス。名前空間の階層で並ぶ |

**保存先**: ローダーは`SaveDataConfig.asset`、管理対象のチェックは`ProjectSettings/Packages/symphonyframework/SaveDataVisibilityConfig.asset`

- ローダーを変えると、その場で`Manuscript`が読み直します。
- `SaveDataConfig`がまだ無い状態で開くと、未生成である旨と`設定アセットを生成`ボタンが出ます。画面を開くだけでは生成しません。

#### Managed Save Data Types

`Content`を継承した型は、どのアセンブリにあってもこの一覧へ並びます。チェックを外した型はManuscriptパネルへ出ません。

| 規則 | 内容 |
| --- | --- |
| 既定値 | テスト用アセンブリ（`nunit.framework`または`UnityEngine.TestRunner`を参照する）の型は`false`、それ以外は`true` |
| 並び | 名前空間の階層。分岐の無い名前空間は1行にまとめる |
| 名前空間の行 | 配下の型をまとめて切り替える。混在しているときは混在表示になり、押すとすべて管理対象になる |
| 保存 | 操作して切り替えた型だけを保存する。画面を開くだけでは設定ファイルは増えない |
| 効く範囲 | **Editorの表示だけ。** `Manuscript`などの実行時APIはチェックに関係なく動く |

### Manuscript パネル

**入口**: `Window > SymphonyFramework > Symphony Administrator`

Managed Save Data Typesでチェックが入っている型を一覧にし、選んだ型をInspectorで編集できます。設定を変えると、開き直さずに一覧が入れ替わります。

Inspectorの編集先はランプで示します。

| ランプ | 編集先 | Load | Save | Delete |
| --- | --- | --- | --- | --- |
| 緑 | 実行中の`Manuscript`のインスタンス | 保存先から読み直す | 保存する | 保存値を消して既定値へ戻す |
| 黄 | パネル専用のインスタンス（保存値を読み込み済み） | パネル専用へ読み込む | 保存する。`Manuscript`へは登録しない | 保存値を消して作り直す |
| 赤 | パネル専用の新しいインスタンス | 同上 | 同上 | 同上 |

ロード中は赤のまま`Loading…`を表示し、終わるまで編集できません。パネル専用のインスタンスを編集すると`未保存の変更あり`が出ます。`Play Mode へ持ち越す`を有効にすると、Play Modeに入るときにその内容を保存先へ書き出します。この設定は開発者ごとの`UserSettings/SymphonyFramework/UserSettingConfig.asset`に保存され、既定は無効です。

## 確かめ方

- Play Mode中に`Manuscript`パネルで型を選び、ランプが緑で、`LoadAsync`後の値が表示されることを見る。
- Play Modeに入らずに保存値を確かめる場合は、パネルの`Load`で読み込む（黄になる）。
- コードから確かめる場合は`Manuscript.GetEntries()`の`IsLoaded`と`SaveDate`をログへ出す。

## 関連

- [Utility](./Utility.md)
- [Architecture.md](../Architecture.md)
- [Deprecations.md](../Deprecations.md)
- [CHANGELOG.md](../../CHANGELOG.md)
