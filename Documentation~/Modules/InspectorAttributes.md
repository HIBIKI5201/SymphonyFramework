# Inspector属性

利用側のフィールドへ付けて、Inspector の表示を安全・分かりやすく変える属性群です。

## 解決する課題と Before / After

タグ名やシーン名の手入力によるタイポ、`[SerializeReference]` の型選択のしづらさ、デバッグ値の誤編集は、Inspector 側の属性 1 行で防げます。属性定義は Runtime、描画 Drawer は Editor に分離されているため、**Player ビルドを太らせません。**

:::tabs
:::tab After（Inspector 属性）
```csharp
using SymphonyFramework.Attribute;
using UnityEngine;

public sealed class EnemySpawner : MonoBehaviour
{
    [DisplayText("実行中に自動更新される残り湧き数です")]
    [SerializeField, ReadOnly] private int _remainingCount;

    [SerializeField, TagSelector] private string _ownerTag;
    [SerializeField, SceneNameSelector(nameof(IsBattleScene))] private string _battleScene;
    [SerializeReference, SubclassSelector] private ISpawnStrategy _strategy;

    private bool IsBattleScene(string sceneName) => sceneName.StartsWith("Battle_");
}
```
:::tab Before（素の Inspector）
```csharp
using UnityEngine;

public sealed class EnemySpawner : MonoBehaviour
{
    [SerializeField] private int _remainingCount; // 誤編集しやすい
    [SerializeField] private string _ownerTag;    // 手入力タイポの温床
    [SerializeField] private string _battleScene; // 同上
    // [SerializeReference] は標準 Inspector だけでは型をドロップダウン選択できない
}
```
:::

- **すること**: 読み取り専用表示、説明テキスト表示、タグ・シーン名・派生型のドロップダウン化、メソッド名による候補絞り込み
- **しないこと**: 実行時の値検証、不正値の自動修正

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | `SymphonyFramework.Attribute`、`SymphonyFramework.Editor` |
| 主な公開型 | `[ReadOnly]` / `[DisplayText]` / `[TagSelector]` / `[SceneNameSelector]` / `[SubclassSelector]` |
| メニューパス | 利用側のフィールドへ属性を付与（設定不要） |
| 設定の保存先 | なし |

## クイックスタート

```csharp
using System;
using SymphonyFramework.Attribute;
using UnityEngine;

public sealed class SpawnerConfig : MonoBehaviour
{
    [SerializeField, TagSelector]
    private string _ownerTag;

    [SerializeField, TagSelector(nameof(IsEnemyTag))]
    private string _targetTag;

    [SerializeField, SceneNameSelector(nameof(IsBattleScene))]
    private string _battleScene;

    [SerializeReference, SubclassSelector(filterMethodName: nameof(IsRuntimeStrategy))]
    private ISpawnStrategy _strategy;

    private static bool IsEnemyTag(string tag) => tag.StartsWith("Enemy");
    private static bool IsRuntimeStrategy(Type type) => !type.Name.StartsWith("Debug");
    private bool IsBattleScene(string sceneName) => sceneName.StartsWith("Battle_");
}
```

## 属性カタログ（機能一覧）

| ID | 属性 | 付ける対象 | 結果 |
| --- | --- | --- | --- |
| ATTR-01 | `[ReadOnly]` | 任意のフィールド | Inspector で編集不可（グレーアウト表示） |
| ATTR-02 | `[DisplayText]` | 任意のフィールド | フィールドの上に説明テキストを表示 |
| ATTR-03 | `[TagSelector]` | `string` | タグのドロップダウン化（絞り込み可） |
| ATTR-04 | `[SceneNameSelector]` | `string` | Build Settings シーン名のドロップダウン化（絞り込み可） |
| ATTR-05 | `[SubclassSelector]` | `[SerializeReference]` | 派生型のドロップダウン化（絞り込み・`includeMono` 可） |

### 絞り込みメソッドの条件

| 項目 | 内容 |
| --- | --- |
| 宣言場所 | フィールドを持つ `MonoBehaviour` / `ScriptableObject` 型（またはその基底型） |
| シグネチャ | `bool <名前>(string)`（`[SubclassSelector]` のみ `bool <名前>(Type)`） |
| アクセス修飾子 | 問わない（`private` 可） |
| static / instance | どちらも可（instance は編集中オブジェクトを対象） |
| 戻り値 | `true` の候補だけ残る |

> [!TIP]
> 絞り込みメソッド名は文字列ではなく `nameof(...)` で渡すと、リネームや綴りミスをコンパイル時に検出できます。

## 実践レシピ

### 多態シリアライズ（`[SubclassSelector]`）と `[ReadOnly]` / `[DisplayText]` の併用

```csharp
using System;
using SymphonyFramework.Attribute;
using UnityEngine;

public interface IDamageCalculator { }

[Serializable]
public sealed class FlatDamageCalculator : IDamageCalculator
{
    public int BaseDamage = 10;
}

public sealed class WeaponSpec : ScriptableObject
{
    [DisplayText("実行中に自動計算された補正値です（手動編集不可）")]
    [SerializeField, ReadOnly]
    private float _cachedDps;

    [DisplayText("攻撃アルゴリズムを選択")]
    [SerializeReference, SubclassSelector(includeMono: false)]
    private IDamageCalculator _calculator;
}
```

## APIリファレンス

| 属性クラス | コンストラクタ・引数 | 公開プロパティ / 対象 |
| --- | --- | --- |
| `DisplayTextAttribute` | `DisplayTextAttribute(string text)` | `string Text` / 任意フィールド上部表示 |
| `ReadOnlyAttribute` | `ReadOnlyAttribute()` | なし / 読み取り専用表示 |
| `TagSelectorAttribute` | `TagSelectorAttribute(string filterMethodName = null)` | なし / `string` タグ選択 |
| `SceneNameSelectorAttribute` | `SceneNameSelectorAttribute(string filterMethodName = null)` | なし / `string` シーン選択 |
| `SubclassSelectorAttribute` | `SubclassSelectorAttribute(bool includeMono = false, string filterMethodName = null)` | なし / `[SerializeReference]` 派生型選択 |

## うまくいかないとき

> [!WARNING]
> 絞り込みメソッドが見つからない・シグネチャ不一致・例外発生時は、毎フレーム描画される関係で Console ログは出さず、**Inspector 上にドロップダウンの代わりに理由テキストが表示されます。** 値を壊すことはありません。

| 起きること | 対処 |
| --- | --- |
| `[SubclassSelector]` が効かない | `[SerializeReference]` 属性を併用する |
| 入れ子 `[Serializable]` クラス内の絞り込みが効かない | 絞り込みメソッドは親の `MonoBehaviour` / `ScriptableObject` 側へ書く |
| 候補が 0 件でドロップダウンが出ない | 絞り込み条件を見直す（既存値はそのまま残る） |

## 守ること

- 絞り込み処理は描画のたびに呼ばれるため、重い計算や I/O を書かない。
- `[SubclassSelector]` の `<null>` は絞り込みに渡されず常に残る。

## Editor機能

各属性は対応する Drawer（`ReadOnlyDrawer`、`DisplayTextDecoratorDrawer`、`TagSelectorDrawer`、`SceneNameSelectorDrawer`、`SubclassSelectorDrawer`）が描画します。メニューや設定はありません。

## 確かめ方

- 属性を付けたコンポーネントを Inspector で開き、ドロップダウン候補とエラー理由表示が出ていないことを確認する。

## 関連

- [AutoEnumGenerator](./AutoEnumGenerator.md)
- [Deprecations.md](../Deprecations.md)
- [CHANGELOG.md](../../CHANGELOG.md)
