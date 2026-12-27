# Manuscript

セーブデータの型ごとにインスタンスをキャッシュし、非同期での読み込み・保存・削除を行います。保存形式と保存先は設定で差し替えられます。名前は音楽の「自筆譜」に由来します。

## 解決する課題と Before / After

`PlayerPrefs` や `File.WriteAllText` が各所に散らばると、**保存形式の変更・破損データの退避とバックアップ復元・同時アクセスの競合防止**が極めて困難になります。`Manuscript` は型単位キャッシュと差し替え可能な `LoaderStrategy` でこれを解決します。

:::tabs
:::tab After（Manuscript）
```csharp
using System;
using SymphonyFramework.ManuscriptModule;

[Serializable]
public sealed class PlayerData : Content
{
    public int Level = 1;
    public int Gold;
}

// 読み込み → キャッシュを直接編集 → 保存（保存先は Project Settings で変更可）
PlayerData data = await Manuscript.LoadAsync<PlayerData>();
data.Gold += 100;
await Manuscript.SaveAsync<PlayerData>();
```
:::tab Before（素の PlayerPrefs / File）
```csharp
string json = PlayerPrefs.GetString("PlayerData", "");
var data = string.IsNullOrEmpty(json) ? new PlayerData() : JsonUtility.FromJson<PlayerData>(json);
data.Gold += 100;
PlayerPrefs.SetString("PlayerData", JsonUtility.ToJson(data));
PlayerPrefs.Save();
// 破損検知・バックアップ・ファイル移行・直列化ロックが全部自前
```
:::

- **すること**: 型ごとのインスタンスキャッシュ、非同期の読込・保存・削除、保存先（`LoaderStrategy`）差し替え、保存日時の自動記録、破損退避と控え復元
- **しないこと**: データの暗号化、クラウド同期、スロット番号管理（必要な場合は独自 `LoaderStrategy` やデータ設計側で対応）

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | `SymphonyFramework.ManuscriptModule` |
| 主な公開型 | `Manuscript` / `Content` / `LoadResult<T>` / `LoadStatusEnum` / `LoaderStrategy` / `PlayerPrefsLoaderStrategy` / `FileLoaderStrategy` / `EntryInfo` / `OperationEnum` / `OperationException` |
| メニューパス | `Project Settings > SymphonyFramework > Manuscript`、`Window > SymphonyFramework > Symphony Administrator` の `Manuscript` パネル |
| 設定の保存先 | `Assets/Settings/SymphonyFramework/SaveDataConfig.asset`（7.5 以前は `Assets/Resources/SymphonyFramework/`） |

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

// 1. 初回は必ず await LoadAsync（または LoadWithResultAsync）
PlayerData data = await Manuscript.LoadAsync<PlayerData>();
data.Gold += 100;

// 2. キャッシュをそのまま保存
await Manuscript.SaveAsync<PlayerData>();

// 3. 読み込み済みなら同期で Get 可能
if (Manuscript.IsLoaded<PlayerData>())
{
    PlayerData cached = Manuscript.Get<PlayerData>();
}
```

## 仕組みとフロー

```mermaid
flowchart LR
  App["ゲームコード"] --> Facade["Manuscript (static)"]
  Facade --> Cache["型単位キャッシュ (直列実行キュー)"]
  Facade --> Strategy["LoaderStrategy (Project Settings で切替)"]
  Strategy --> PP["JsonUtility / Newtonsoft (PlayerPrefs)"]
  Strategy --> File["FileLoaderStrategy (一時書込 + .bak 控え)"]
  Strategy --> Custom["独自 LoaderStrategy (暗号化 / クラウド)"]
```

1. **データは型ごとに 1 つのインスタンスとしてキャッシュされます。**
2. **初回は必ず `await Manuscript.LoadAsync<T>()` で読みます。** `Get<T>()` は読み込み済みの値だけを返します。
3. **同じ型への操作は 1 つずつ順番に実行されます。** 同時 `LoadAsync` は 1 回の読込を共有し、キャンセルは呼び出しごとに独立します。
4. **読み直すとインスタンスが差し替わります。** `LoadAsync` / `DeleteAsync` 後は前の参照を `Dispose()` するため、戻り値か `Get<T>()` で取り直してください。

## 使い分け

| 要件 | 選ぶ手段 | 備考 |
| --- | --- | --- |
| 単純なデータ・標準設定のまま手早く始める | 既定の `JsonUtilityLoaderStrategy` | Unity 標準 `[Serializable]` 規則に従う |
| Dictionary 等を含む JSON 変換 | `NewtonsoftLoaderStrategy` | PlayerPrefs 保存のまま変換器のみ変更 |
| ローカルファイルへ保存＋バックアップ復元 | `JsonUtilityFileLoaderStrategy` / `NewtonsoftFileLoaderStrategy` | 途中終了しても直前の保存値が残る |
| 暗号化・クラウド連携・独自形式 | `LoaderStrategy` / `FileLoaderStrategy` / `PlayerPrefsLoaderStrategy` 継承 | Project Settings の選択肢に自動で並ぶ |

## 実践レシピ

### 壊れたセーブデータをプレイヤーへ知らせる

```csharp
using SymphonyFramework.ManuscriptModule;

LoadResult<PlayerData> result = await Manuscript.LoadWithResultAsync<PlayerData>(destroyCancellationToken);

if (result.Status == LoadStatusEnum.RecoveredFromBackup)
{
    ShowMessage("1 つ前のセーブデータから復元しました。");
}
else if (result.Status == LoadStatusEnum.Corrupted)
{
    ShowMessage("セーブデータを読めないため、最初から始めます。");
}

PlayerData data = result.Data;
```

### 保存先フォルダをカスタマイズする（`FileLoaderStrategy`）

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

### 保存失敗時のコンテキスト取得（`OperationException`）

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

## 機能一覧

| ID | 機能 | 使う API | 結果 |
| --- | --- | --- | --- |
| SAVE-01 | 読み込み | `Manuscript.LoadAsync<T>()` | 保存先から読み、キャッシュしたインスタンスを返す |
| SAVE-02 | 取得 | `Manuscript.Get<T>()` / `IsLoaded<T>()` | 読み込み済みインスタンス取得・判定 |
| SAVE-03 | 保存 | `Manuscript.SaveAsync<T>()` | キャッシュを保存先へ書き込む |
| SAVE-04 | 削除 | `Manuscript.DeleteAsync<T>()` | 保存値を消しキャッシュを既定値へ戻す |
| SAVE-05 | 存在確認 | `Manuscript.Exists<T>()` | 保存先にデータがあるか調べる |
| SAVE-06 | キャッシュ一覧 | `Manuscript.GetEntries()` | 型名昇順の `EntryInfo` スナップショット |
| SAVE-07 | 保存先差し替え | `LoaderStrategy` 継承 | Project Settings の選択肢へ自動追加 |
| SAVE-08 | 読込経路確認 | `Manuscript.LoadWithResultAsync<T>()` | 内容＋復元経路（`LoadStatusEnum`）を返す |
| SAVE-09 | ファイル保存 | `FileLoaderStrategy` | 一時ファイル経由で置換し `.bak` 控えを保持 |

## APIリファレンス

:::details `Manuscript`（static）メソッド・主要型一覧
| メソッド | 戻り値 | 説明 |
| --- | --- | --- |
| `LoadAsync<T>(CancellationToken = default)` / `(Type, CancellationToken)` | `Awaitable<T>` / `Awaitable` | 読込・キャッシュ格納（未保存時は既定値生成） |
| `LoadWithResultAsync<T>(CancellationToken = default)` / `(Type, CancellationToken)` | `Awaitable<LoadResult<T>>` | 内容と読込経路 `Status` を返す |
| `Get<T>()` / `Get(Type)` | `T` / `Content` | 読込済みキャッシュ取得（未読込は `InvalidOperationException`） |
| `SaveAsync<T>(CancellationToken = default)` / `(Type, CancellationToken)` | `Awaitable` | キャッシュを保存先へ書く |
| `DeleteAsync<T>(CancellationToken = default)` / `(Type, CancellationToken)` | `Awaitable` | 保存値を消しキャッシュを既定値へ戻す |
| `Exists<T>()` / `Exists(Type)` | `bool` | 保存先に永続化データがあるか確認 |
| `IsLoaded<T>()` / `IsLoaded(Type)` | `bool` | メモリキャッシュが読込済みか確認 |
| `GetEntries()` | `IReadOnlyList<EntryInfo>` | 追跡中の全スナップショット |

| 型 | 種別 | 主なメンバー / 説明 |
| --- | --- | --- |
| `Content` | `abstract class : IDisposable` | `public string SaveDate`, `virtual void Dispose()` |
| `LoaderStrategy` | `abstract class` | 必須 6 メソッド、任意 `LoadBackupJsonAsync` / `SetAsideCorruptedAsync` |
| `PlayerPrefsLoaderStrategy` | `abstract class` | PlayerPrefs I/O 実装済み中間基底 |
| `FileLoaderStrategy` | `abstract class` | ファイル I/O（一時書込＋`.bak`）実装済み中間基底 |
| `LoadResult<T>` / `LoadStatusEnum` | `readonly struct` / `enum` | `Loaded` / `CreatedDefault` / `RecoveredFromBackup` / `Corrupted` |
| `EntryInfo` | `readonly struct` | `Type DataType`, `Content Data`, `bool IsLoaded`, `string SaveDate` |
| `OperationEnum` / `OperationException` | `enum` / `Exception` | `Operation`, `DataType`, `LoaderType` |
:::

## うまくいかないとき

| 起きること | この機能の動き | 対処 |
| --- | --- | --- |
| 未読み込みの型を `Get<T>()` した | `InvalidOperationException` | 先に `await Manuscript.LoadAsync<T>()` を呼ぶ |
| 初期化前に呼んだ | `NotInitializedException` | Play 開始後の初期化後に呼ぶ |
| 保存先で失敗した | `OperationException` | `Operation` / `DataType` / `LoaderType` を確認 |
| 保存値が壊れていた | 警告を出し控え復元または既定値、壊れた値は退避 | `LoadWithResultAsync<T>()` の `Status` で判定 |
| 読み直したのに古い参照が変わらない | 読み直しは新インスタンスに差し替わる | 戻り値か `Get<T>()` で取り直す |
| 読込中にローダー設定を変えた | `InvalidOperationException` | もう一度読み込む |

## 守ること

- 保存型は `Content` を継承した引数なしコンストラクタを持つ具象 class にする。
- **`Data != null` を読み込み済み判定に使わず、`IsLoaded<T>()` / `EntryInfo.IsLoaded` を使う。**
- 独自ローダーの非同期メソッドは `null` を返さず、`SymphonyFramework.Utility.Awaitable.Completed()` や `FromResult(json)` を返す。
- 独自ローダーの中から同じ型の `Manuscript` 操作を待たない（デッドロック防止）。
- 旧 `SaveStore` からの移行は [Migration7.md](../Migration7.md) を参照。

## Editor機能

### Manuscript設定

**入口**: `Project Settings > SymphonyFramework > Manuscript`（保存先: `SaveDataConfig.asset`、`SaveDataVisibilityConfig.asset`）

- `Loader`: `[SerializeReference]` で `LoaderStrategy` を選択（変更すると即座に再読込）。
- `Managed Save Data Types`: `Manuscript` パネルの表示対象を名前空間ツリーで選択（**Editor 表示のみ**で実行時 API には影響しません）。

![Project Settings の Manuscript 設定画面](../Images/manuscript/project-settings.png)

### Manuscript パネル

**入口**: `Window > SymphonyFramework > Symphony Administrator` の `Manuscript` パネル

| ランプ | 編集先 | Load / Save / Delete |
| --- | --- | --- |
| 緑 | 実行中の `Manuscript` インスタンス | 保存先から再読込 / 保存 / 消去して既定値化 |
| 黄 | パネル専用インスタンス（読込済み） | パネル専用へ読込 / 保存（`Manuscript` 未登録） / 消去して再作成 |
| 赤 | パネル専用の新しいインスタンス | 同上 |

`Play Mode へ持ち越す`（`UserSettings/` 保存、既定 OFF）を ON にすると、Play Mode 開始時に編集内容を保存先へ書き出します。

![Play Mode 中の Symphony Administrator Manuscript パネル（緑ランプ接続中）](../Images/manuscript/admin-panel.png)

## 確かめ方

- Play Mode 中に `Manuscript` パネルで対象型を選び、緑ランプで `LoadAsync` 後の値が表示されることを確認する。
- コードからは `Manuscript.GetEntries()` の `IsLoaded` と `SaveDate` を出力して確認する。

## 関連

- [Utility](./Utility.md)
- [Architecture.md](../Architecture.md)
- [Deprecations.md](../Deprecations.md)
- [CHANGELOG.md](../../CHANGELOG.md)
