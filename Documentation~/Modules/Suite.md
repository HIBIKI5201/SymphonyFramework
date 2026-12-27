# Suite

まとめてロードする複数シーンと依存関係を 1 つのアセット（`SuiteAsset`）として定義し、[Attacca](./Attacca.md) へ渡して依存順にロードします。**Suite は Attacca の機能の 1 つで、専用の入口クラスはありません。** 名前は音楽の「組曲」に由来します。

## 解決する課題と Before / After

「町（地形＋NPC＋UI）」「ダンジョン（ベース＋敵＋UI）」のように複数シーンで成り立つ場面を手作業でロード・アンロードすると、読み込み順のバグや、**共通 UI シーンをうっかりアンロードしてしまう事故**が頻発します。`Suite` は DAG（依存グラフ）の事前検証と参照カウント保護でこの事故を防ぎます。

:::tabs
:::tab After（Suite + Attacca）
```csharp
using SymphonyFramework.AttaccaModule;
using SymphonyFramework.SuiteModule;
using UnityEngine;

public sealed class BlockSwitcher : MonoBehaviour
{
    [SerializeField] private SuiteAsset _townBlock;
    [SerializeField] private SuiteAsset _dungeonBlock;

    public async Awaitable EnterDungeonAsync()
    {
        // 両方の Suite に含まれる共通シーンは落とさず、差分だけ依存順に入れ替える
        await Attacca.CrossLoadAsync(_townBlock, _dungeonBlock, token: destroyCancellationToken);
    }
}
```
:::tab Before（手動の複数シーンロード）
```csharp
// 1. ベースを読み終わるまで props / NPC を待たせる制御を自前で書く
// 2. 町からダンジョンへ移るとき、共通の UI シーンを消さないよう差分判定を自前で書く
// 3. 循環依存やシーン名漏れは実行時まで気づけない
```
:::

- **すること**: `Depends On` 依存関係の検証、段階ごとの並列ロード、ブロック単位アンロード、複数ブロックで共有するシーンの保持カウント管理
- **しないこと**: Additive 以外のロード、`LoadAsync` 失敗時の自動巻き戻し（`CrossLoadAsync` は巻き戻します）、ブロック外ロード済みシーンのアンロード

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | 操作は `SymphonyFramework.AttaccaModule`、型は `SymphonyFramework.SuiteModule` |
| 主な公開型 | `Attacca` / `SuiteAsset` / `SuiteEntry` / `SuiteInfo` / `SuiteLoadStateEnum` / `SuitePlanException` |
| メニューパス | `Assets > Create > Symphony Framework > Suite` |
| 設定の保存先 | 利用側プロジェクトの `SuiteAsset` アセット |

## クイックスタート

`Assets > Create > Symphony Framework > Suite` でアセットを作成し、次のように `Depends On` を設定します。

```text
Suite: TownBlock
├─ Town_Base   Depends On: []             Priority: 10  Is Persistent: ✔
├─ Town_Props  Depends On: [Town_Base]    Priority: 0
├─ Town_Npc    Depends On: [Town_Base]    Priority: 0
└─ Town_Ui     Depends On: [Town_Props]   Priority: 0
```

この定義は「`Town_Base` → `Town_Props` & `Town_Npc`（並列） → `Town_Ui`」の 3 段階に自動解決されます。コードからは `Attacca.LoadAsync(_townBlock)` または `Attacca.CrossLoadAsync(_townBlock, _dungeonBlock)` を呼ぶだけです。

## 仕組みとフロー

```mermaid
flowchart LR
  subgraph L1["段階 1"]
    Base["Town_Base (Priority: 10 / Persistent)"]
  end
  subgraph L2["段階 2 (並列ロード)"]
    Props["Town_Props"]
    Npc["Town_Npc"]
  end
  subgraph L3["段階 3"]
    Ui["Town_Ui"]
  end
  Base --> Props
  Base --> Npc
  Props --> Ui
```

1. **ロード順は `Depends On` だけで決まります。** エントリの並び順は影響せず、依存のないシーン同士は同じ段階で並列ロードします。
2. **シーンごとに保持カウントを記録します。** 複数 Suite が共有するシーンは、保持が空になるまでアンロードされません。
3. **Suite ロード開始前から既に存在したシーンは外部所有扱いです。** どの Suite のアンロードでも落ちません。
4. **`LoadSceneMode.Single` や名前指定の `Attacca.UnloadAsync` では Suite 保持シーンを落とせません。** 警告を出して `false` を返します。

## 使い分け

| 場面 | 渡すもの | 特徴 |
| --- | --- | --- |
| 依存関係を持つ場面（ベース＋背景＋UI 群）を切り替えたい | `SuiteAsset` | DAG を事前検証し、共通シーンを落とさず切替可能 |
| 1〜数シーンの単純な遷移・`LoadSceneMode.Single` | シーン名か `Movimento`（[Attacca](./Attacca.md)） | アセット不要でコードから直接指定 |

## 実践レシピ

### Suiteを切り替える

`Attacca.CrossLoadAsync` の前後には、`SuiteAsset` と `Movimento` をどの組み合わせでも渡せます。順序の選び方と段階切替は [Attacca](./Attacca.md#シーンを切り替える) と同じです。

- **前後の両方にあるシーンは、どの順序でも落とさず、眠らせません。**
- 次の Suite のシーンはすべて眠らせてロードし、依存の段階順に起こして前の段階の初期化完了を待ってから次を起こします。
- 依存誤りがあれば、前の Suite を消す前に `SuitePlanException` を投げます。

### 進捗通知と計画エラーのハンドリング付きでロードする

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

## 機能一覧

| ID | 機能 | 使う API・操作 | 結果 |
| --- | --- | --- | --- |
| BLK-01 | ブロックの定義 | `Assets > Create > Symphony Framework > Suite` | シーン、依存、優先度、残すかどうかを持つアセットを作る |
| BLK-02 | 依存の検証 | `SuiteAsset` の Inspector | 段階数と各段階のシーン、または異常一覧を表示 |
| BLK-03 | ロード | `Attacca.LoadAsync` | 全シーンを依存順にロード（進捗は 0〜1） |
| BLK-04 | アンロード | `Attacca.UnloadAsync` | 保持を解き、保持が残らないシーンだけアンロード |
| BLK-05 | ブロックの切り替え | `Attacca.CrossLoadAsync` | 共通シーンを残したまま差分だけ入替 |
| BLK-06 | 状態の照会 | `Attacca.IsLoaded` / `TryGetSuiteInfo` / `GetSuiteInfos` | 名前、状態、進捗、保持シーン、段階数を返す |

## APIリファレンス

:::details `SuiteAsset` 設定項目・`Attacca` の Suite 操作 API・状態型
| フィールド | 内容 |
| --- | --- |
| `Suite Name` | ブロックの識別名。空ならアセット名を使用 |
| `Entries > Scene Name` | Build Settings のシーン名 |
| `Entries > Depends On` | このシーンより先にロードを完了させるシーン名 |
| `Entries > Priority` | Active Scene 選択の優先度 |
| `Entries > Is Persistent` | アンロードしても残す |

| メソッド（`Attacca` static） | 戻り値 | 説明 |
| --- | --- | --- |
| `LoadAsync(SuiteAsset suite, IProgress<float> progress = null, CancellationToken token = default)` | `Awaitable<bool>` | 依存順に各段階を並列ロード |
| `UnloadAsync(SuiteAsset suite, IProgress<float> progress = null, CancellationToken token = default)` | `Awaitable<bool>` | 保持を解放し、他保持が無いシーンをアンロード |
| `IsLoaded(SuiteAsset suite)` | `bool` | 追跡中か（ロード中も `true`） |
| `TryGetSuiteInfo(SuiteAsset suite, out SuiteInfo suiteInfo)` | `bool` | アセット単位の状態スナップショット |
| `TryGetSuiteInfo(string suiteName, out SuiteInfo suiteInfo)` | `bool` | 名前単位の状態スナップショット |
| `GetSuiteInfos()` | `IReadOnlyList<SuiteInfo>` | 追跡中の全 Suite 状態 |

| 型 | 種別 | メンバー / 説明 |
| --- | --- | --- |
| `SuiteAsset` | `ScriptableObject` | `string SuiteName`, `IReadOnlyList<SuiteEntry> Entries` |
| `SuiteEntry` | `class` | `string SceneName`, `IReadOnlyList<string> DependsOn`, `int Priority`, `bool IsPersistent` |
| `SuiteInfo` | `readonly struct` | `string SuiteName`, `SuiteLoadStateEnum State`, `float Progress`, `IReadOnlyList<string> HeldSceneNames`, `int LayerCount` |
| `SuitePlanException` | `Exception` | `string SuiteName`, `IReadOnlyList<string> Descriptions` |
:::

> [!NOTE]
> 7.9 までの `Suite` クラス（`Suite.LoadAsync` など）は警告付きで残っており、8.0.0 で削除予定です（[Deprecations.md](../Deprecations.md)）。

## 状態

| 状態（`SuiteLoadStateEnum`） | 意味 |
| --- | --- |
| `None` | 追跡していない |
| `Loading` | ロード中（失敗・キャンセル後もこの状態のまま残る） |
| `Complete` | 全シーンのロードが完了した |
| `Unloading` | アンロード中 |

| シーンの状況 | ロード時 | アンロード時 |
| --- | --- | --- |
| どこからも保持・ロードされていない | ロードして保持へ加える | 保持が空ならアンロード |
| 他の Suite が保持している | ロードせず保持だけ加える | 保持が残るため維持 |
| Suite 外でロード済み | ロードせず保持だけ加える | **アンロードしない** |
| `Is Persistent` が有効 | 通常どおりロード | **アンロードしない** |

## うまくいかないとき

| 起きること | この機能の動き | 対処 |
| --- | --- | --- |
| 重複・自己依存・未存在依存・循環依存・空名 | `SuitePlanException` を投げる | Inspector の検証結果を見て全件まとめて直す |
| `LoadAsync` が失敗・キャンセルした | 巻き戻さず `Loading` のまま保持を記録 | 再実行で未完了段階から再開、または `UnloadAsync` で掃除 |
| 同名の別 Suite を 2 つロード | `InvalidOperationException` | `Suite Name` を重複させない |
| ロード中にアンロード等 | `InvalidOperationException` | 前の処理完了を待つ |

## 守ること

- **`Depends On` には「先に読むシーン」を書く。**
- 手動で切り替える場合も「次をロード → 前をアンロード」の順を守る（原則 `Attacca.CrossLoadAsync` を使用）。
- Play 開始時から使う Suite は `SceneLoadConfig` の「初期化時にロードする Suite」へ登録する（[Attacca](./Attacca.md#play開始時の初期シーン処理)）。

## Editor機能

| 機能 | 内容 |
| --- | --- |
| Symphony Administrator `Attacca` パネル内 Suite 欄 | Play Mode 中に状態・進捗・段階数・保持シーン一覧を表示 |
| `SuiteAsset` Inspector | 依存検証結果（段階数と各段階のシーン名、またはエラー全件）を表示 |
| `Depends On` 候補絞り込み | 同じ Suite 内のシーンだけを選択肢に表示 |

## 確かめ方

- Play Mode 前に `SuiteAsset` の Inspector で段階構成と異常ゼロを確認し、Play Mode 中に `Attacca` パネルの `Suite` 欄で `Complete` と保持シーンを確認する。
- 実例は Package Manager から導入できる `Suite Sample` と [ActionGameSample](../SamplesGuide.md) にある。

## 関連

- [Attacca](./Attacca.md)
- [Deprecations.md](../Deprecations.md)
- [CHANGELOG.md](../../CHANGELOG.md)
