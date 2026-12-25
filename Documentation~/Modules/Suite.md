# Suite

まとめてロードする複数シーンと、その依存関係を1つのアセットとして定義し、[Attacca](./Attacca.md)へ渡して依存順にロードします。**SuiteはAttaccaの機能の1つで、専用の入口はありません。**名前は音楽の「組曲」。いくつもの楽曲を1つの作品として続けて演奏するように、複数のシーンを1つの場面として扱います。

## 目的と範囲

「町」「ダンジョン」のような、いくつものシーンで成り立つ場面を1回の呼び出しで切り替えられるようにします。

- **すること**: 依存関係の検証、依存順（段階ごと）のロード、ブロック単位のアンロード、複数ブロックで共有するシーンの保持の管理
- **しないこと**: Additive以外のロード（既存のシーンを一掃するときは、シーン名を指定する[Attacca](./Attacca.md)のロード）、`LoadAsync`の失敗時の巻き戻し（切り替えは`CrossLoadAsync`が巻き戻す）、ブロックの外でロードされたシーンのアンロード

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | 操作は`SymphonyFramework.AttaccaModule`、型は`SymphonyFramework.SuiteModule` |
| 主な公開型 | `Attacca` / `SuiteAsset` / `SuiteEntry` / `SuiteInfo` / `SuiteLoadStateEnum` / `SuitePlanException` |
| メニューパス | `Assets > Create > Symphony Framework > Suite` |
| 設定の保存先 | 利用側プロジェクトの `SuiteAsset` アセット |

## 仕組みの要点

1. **ロード順は`Depends On`だけで決まります。** 依存の無いシーンどうしは同じ段階で同時にロードし、エントリの並び順は影響しません。
2. **シーンごとに「どのブロックが保持しているか」を記録し、保持が空になったときだけアンロードします。** 同じシーンを複数のブロックへ書けます。
3. **ブロックのロードを始めた時点で既にロードされていたシーンは、利用側の持ち物として扱います。** どのブロックのアンロードでも落ちません。
4. **`LoadSceneMode.Single`のロードでも、ブロックが保持しているシーンは残ります。** 片付けるには`SuiteAsset`を渡してアンロードします。
5. **シーン名を指定したロードと同じ仕組みで動きます。** 依存注入、`IInitializeAsync`、優先度によるActive Sceneの選択も同じに働きます。
6. **ブロックが保持しているシーンは、シーン名を指定した`Attacca.UnloadAsync`では落とせません。** 警告が出て`false`が返ります。`SuiteAsset`を渡して片付けます。

## 使い分け

| 場面 | 渡すもの | 特徴 |
| --- | --- | --- |
| 依存関係を持つ場面（ベース＋背景＋UI群）を切り替えたい | `SuiteAsset` | DAGを事前検証し、共通シーンを落とさず切替できる |
| 1〜数シーンの単純な遷移・`LoadSceneMode.Single` | シーン名か`Movimento`（[Attacca](./Attacca.md)） | アセット作成不要で、コードから直接シーン名を指定できる |

## 機能一覧

| ID | 機能 | 使うAPI・操作 | 結果 |
| --- | --- | --- | --- |
| BLK-01 | ブロックの定義 | `Assets > Create > Symphony Framework > Suite` | シーン、依存、優先度、残すかどうかを持つアセットを作る |
| BLK-02 | 依存の検証 | `SuiteAsset`のInspector | ロードの段階数と各段階のシーン、または検出した異常をすべて表示する |
| BLK-03 | ロード | `Attacca.LoadAsync` | 全シーンを依存順にロードする。進捗はブロック全体で0から1 |
| BLK-04 | アンロード | `Attacca.UnloadAsync` | ブロックの保持を解き、保持が残らないシーンだけをアンロードする |
| BLK-05 | ブロックの切り替え | `Attacca.CrossLoadAsync` | 共通のシーンを残したまま、差分だけを入れ替える |
| BLK-06 | 状態の照会 | `Attacca.IsLoaded` / `TryGetSuiteInfo` / `GetSuiteInfos` | ブロック名、状態、進捗、保持シーン、段階数を返す |

アセットの項目は次のとおりです。

| フィールド | 内容 |
| --- | --- |
| Suite Name | ブロックの識別名。空ならアセット名を使う。6.xの`Block Name`の値はそのまま読み込む |
| Entries > Scene Name | ロードするシーン名。Build Settingsのシーンから選ぶ |
| Entries > Depends On | **このシーンより先にロードを完了させるシーン名。** 候補は同じブロックのシーンだけ |
| Entries > Priority | Active Sceneの選択に使う優先度。`Movimento`と同じ意味 |
| Entries > Is Persistent | ブロックをアンロードしてもこのシーンを残す |

## クイックスタート

次の定義では、`Town_Base`を先に読み、`Town_Props`と`Town_Npc`を同時に読み、最後に`Town_Ui`を読む3段階になります。

```text
Suite: TownBlock
├─ Town_Base   Depends On: []             Priority: 10  Is Persistent: ✔
├─ Town_Props  Depends On: [Town_Base]    Priority: 0
├─ Town_Npc    Depends On: [Town_Base]    Priority: 0
└─ Town_Ui     Depends On: [Town_Props]   Priority: 0
```

```csharp
using SymphonyFramework.AttaccaModule;
using SymphonyFramework.SuiteModule;
using UnityEngine;

public sealed class BlockSwitcher : MonoBehaviour
{
    [SerializeField] private SuiteAsset _townBlock;
    [SerializeField] private SuiteAsset _dungeonBlock;

    private async Awaitable EnterDungeonAsync()
    {
        // 両方のブロックにあるシーンは、落とさずそのまま使う。
        await Attacca.CrossLoadAsync(_townBlock, _dungeonBlock, token: destroyCancellationToken);
    }
}
```

## 実践レシピ

### Suiteを切り替える

`Attacca.CrossLoadAsync`の前後には、`SuiteAsset`と`Movimento`をどの組み合わせでも渡せます。順序の選び方と段階を分けた切り替えは、[Attacca](./Attacca.md#シーンを切り替える)と同じです。

- **前後の両方にあるシーンは、どの順序でも落とさず、眠らせません。**
- 消すのは、前のブロックだけが保持しているシーンです。他のブロックが保持するシーン、ブロックの外でロードされたシーン、`Is Persistent`のシーンは残ります。
- 次のブロックのシーンは、どの順序でもすべて眠らせてロードします。その後、依存の段階順に起こし、前の段階の初期化が終わってから次の段階を起こします。
- 依存関係に誤りがあれば、前のブロックを消す前に`SuitePlanException`を投げます。
- 次のブロックのロードに失敗した場合は、`LoadAsync`と違い、ロード済みの分も片付けます。

### 進捗通知と計画エラーのハンドリング付きでロードする

編集直後のアセットやテスト構成での依存不備を安全に補足したい場合、`SuitePlanException`をキャッチして`Descriptions`の一覧を出力します。

```csharp
using System;
using SymphonyFramework.AttaccaModule;
using SymphonyFramework.SuiteModule;
using UnityEngine;

public sealed class SafeBlockLoader : MonoBehaviour
{
    [SerializeField] private SuiteAsset _stageBlock;

    public async Awaitable<bool> TryLoadStageAsync()
    {
        IProgress<float> progress = new Progress<float>(
            value => Debug.Log($"Suite Progress: {value:P0}"));

        try
        {
            return await Attacca.LoadAsync(_stageBlock, progress, destroyCancellationToken);
        }
        catch (SuitePlanException planError)
        {
            Debug.LogError($"{planError.SuiteName} の定義不備:\n" + string.Join("\n", planError.Descriptions));
            return false;
        }
    }
}
```

## APIリファレンス

### `Attacca`（static）のうちSuiteを扱うもの

| メソッド | 戻り値 | 説明 |
| --- | --- | --- |
| `LoadAsync(SuiteAsset suite, IProgress<float> progress = null, CancellationToken token = default)` | `Awaitable<bool>` | 依存順に各段階を並列ロードする |
| `UnloadAsync(SuiteAsset suite, IProgress<float> progress = null, CancellationToken token = default)` | `Awaitable<bool>` | 保持を解放し、他ブロックや外部保持がないシーンをアンロードする |
| `IsLoaded(SuiteAsset suite)` | `bool` | ブロックが追跡中かどうかを返す（ロード中も`true`） |
| `TryGetSuiteInfo(SuiteAsset suite, out SuiteInfo suiteInfo)` | `bool` | ブロックの状態スナップショットを取得。同名の別アセットは対象にしない |
| `TryGetSuiteInfo(string suiteName, out SuiteInfo suiteInfo)` | `bool` | 指定名のブロック状態スナップショットを取得 |
| `GetSuiteInfos()` | `IReadOnlyList<SuiteInfo>` | 追跡中の全ブロック状態を取得 |

7.9までの`Suite`クラス（`Suite.LoadAsync`など）は、警告付きで残っています。8.0.0で削除します（[Deprecations.md](../Deprecations.md)）。

### アセット・状態型・例外

| 型 | 種別 | メンバー / 説明 |
| --- | --- | --- |
| `SuiteAsset` | `ScriptableObject` | `string SuiteName`, `IReadOnlyList<SuiteEntry> Entries` |
| `SuiteEntry` | `class` | `string SceneName`, `IReadOnlyList<string> DependsOn`, `int Priority`, `bool IsPersistent` |
| `SuiteInfo` | `readonly struct` | `string SuiteName`, `SuiteLoadStateEnum State`, `float Progress`, `IReadOnlyList<string> HeldSceneNames`, `int LayerCount` |
| `SuitePlanException` | `Exception` | `string SuiteName`, `IReadOnlyList<string> Descriptions`（検出した依存異常の全一覧） |

## 状態

`SuiteInfo.State`は`SuiteLoadStateEnum`の値をとります。

| 状態 | 意味 |
| --- | --- |
| `None` | 追跡していない |
| `Loading` | ブロックのシーンをロード中。失敗・キャンセルした後もこの状態のまま残る |
| `Complete` | ブロックの全シーンのロードが完了した |
| `Unloading` | ブロックのシーンをアンロード中 |

シーンごとの保持は次の規則で決まります。

| 状況 | ロード時 | アンロード時 |
| --- | --- | --- |
| どのブロックも保持しておらず、ロードもされていない | ロードして保持へ加える | 保持が空になればアンロードする |
| 他のブロックが保持している | ロードせず保持だけ加える | 保持が残るのでアンロードしない |
| ブロックの外でロード済み | ロードせず保持だけ加える | **アンロードしない** |
| `Is Persistent`が有効 | 通常どおりロードする | **アンロードしない** |

## うまくいかないとき

| 起きること | この機能の動き | 対処 |
| --- | --- | --- |
| シーン名の重複、自分への依存、存在しないシーンへの依存、循環依存、空のシーン名・依存 | `SuitePlanException`を投げる。`Descriptions`と`Message`に検出した異常がすべて入る | Inspectorの検証結果を見て、全件をまとめて直す |
| ロードに失敗した、キャンセルした | ロード済みのシーンを巻き戻さない。使えるようになったシーンの保持だけを記録し、状態は`Loading`のまま。使えなかったシーンの保持は解く | `LoadAsync`をもう一度呼ぶと未完了の段階から再試行する。`UnloadAsync`を呼ぶと成立済みの保持を片付ける |
| 同じ名前のブロックを2つロードした | `InvalidOperationException`を投げる | `Suite Name`を重ならないようにする |
| ロード中にアンロード、アンロード中にロードした | `InvalidOperationException`を投げる | 前の処理を待ってから呼ぶ |
| ロード完了済みの同じアセットをロードした | 何もせず成功する | 対処は要らない |
| ブロックの外でロードしたシーンが残る | どのブロックのアンロードでも落とさない | シーン名を指定した`Attacca.UnloadAsync`で落とす |

## 守ること

- **`Depends On`には「先に読むシーン」を書く。** `A`の後に`B`を読みたい場合は、`B`のエントリへ`A`を書く。
- ブロックを切り替えるときは`Attacca.CrossLoadAsync`を使う。`LoadAsync`と`UnloadAsync`を並べて書く場合は「次をロード → 前をアンロード」の順にする。逆にすると、両方に属するシーンの保持が一度空になり、アンロードと再ロードが走る。
- ブロックが読むシーンは、利用側のBuild Settingsへ登録する。
- Play開始時から使うブロックは、`SceneLoadConfig`の「初期化時にロードするSuite」へ入れる。初期シーンの後でロードされ、起動時のシーン整理でも残る（[Attacca](./Attacca.md#play開始時の初期シーン処理)）。

## Editor機能

| 機能 | 内容 |
| --- | --- |
| Symphony Administrator の Attacca パネルにある Suite 欄 | Play Mode中、追跡しているブロックの名前、状態、進捗、段階数、保持しているシーン名を一覧表示する |
| `SuiteAsset`のInspector | 依存の検証結果を表示する。解決できる場合は段階数と各段階のシーン名、できない場合は検出した異常をすべて並べる |
| `Depends On`の候補の絞り込み | 同じブロックに登録済みのシーンだけを選択肢に出す。保存済みの依存は、エントリから消えた後も選択肢に残る |

`Depends On`の候補は、エントリが1件も無いブロックでは空になります。先に`Scene Name`を埋めてください。

## 確かめ方

- Play Modeに入る前に`SuiteAsset`のInspectorを開き、段階数と各段階のシーンが意図どおりかを見る。循環や存在しない依存はここで分かる。
- Play Mode中に`Attacca`パネルの`Suite`欄を開き、ブロックの状態が`Complete`になり、保持しているシーンが想定どおりかを見る。
- 利用例はPackage Managerからインポートできる Suite Sample にある。

## 関連

- [Attacca](./Attacca.md)
- [Deprecations.md](../Deprecations.md)
- [CHANGELOG.md](../../CHANGELOG.md)
