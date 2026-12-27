# AutoEnumGenerator

Build Settings のシーン一覧、タグ、レイヤー、Audio Group から **C# の enum を自動生成**し、手書き文字列のタイポをゼロにします。

## 解決する課題と Before / After

シーン名・タグ名・Audio グループ名を文字列リテラルで書くと、名前を変更した際にコンパイルは通るのに**実行時になって初めて壊れる**事故が起きます。`AutoEnumGenerator` は設定変更を自動検知して enum を再生成します。

:::tabs
:::tab After（AutoEnumGenerator）
```csharp
using SymphonyFramework.AttaccaModule;
using SymphonyFramework.Enum;
using SymphonyFramework.SonorityModule;

// 綴り間違いやシーン削除をコンパイルエラーで検知できる
AudioSource se = Sonority.GetSource(nameof(AudioGroupTypeEnum.SE));
await Attacca.LoadAsync(SceneListEnum.Game.ToString());
```
:::tab Before（手書きマジックストリング）
```csharp
// "Gam" と打ち間違えても、実行してその遷移を踏むまで気づけない
AudioSource se = Sonority.GetSource("SE_Old");
await Attacca.LoadAsync("Gam");
```
:::

- **すること**: 変更を検知した enum 再生成、C# 識別子にできない名前の解決（予約語は `@` エスケープ）、`SymphonyFramework.Enum` アセンブリ管理
- **しないこと**: 生成 enum の手編集保持（再生成で上書き）、ポーズカテゴリー生成（[Fermata](./Fermata.md#ポーズカテゴリーの生成)）

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | `SymphonyFramework.Editor`（生成物は `SymphonyFramework.Enum`） |
| 主な公開型 | `AutoEnumGenerator` / `EnumGenerator` / `AutoEnumGeneratorConfig` |
| メニューパス | 自動実行。手動生成は `Window > SymphonyFramework > Symphony Administrator` の `Auto Enum Generator` パネル |
| 設定の保存先 | `ProjectSettings/Packages/symphonyframework/AutoEnumGeneratorConfig.asset` |

## クイックスタート

1. `Window > SymphonyFramework > Setup` で `Auto Enum Generator` を ON にします。
2. Build Settings へシーンを追加・保存するだけで、`Assets/Scripts/SymphonyFramework/SceneListEnum.cs` が自動生成されます。
3. 利用側のコード（自前 asmdef を使う場合は `SymphonyFramework.Enum` を参照追加）で `SceneListEnum` や `AudioGroupTypeEnum` を使います。

```csharp
// 生成結果のイメージ（手で編集しないでください）
namespace SymphonyFramework.Enum
{
    public enum SceneListEnum
    {
        Title = 0,
        Game = 1,
    }
}
```

## 仕組みとフロー

```mermaid
flowchart LR
  BS["Build Settings"] --> Gen["AutoEnumGenerator (変更検知・デバウンス)"]
  TM["TagManager.asset"] --> Gen
  AC["AudioConfig.asset"] --> Gen
  Gen --> Res["識別子解決 (予約語は @ 付きで保持)"]
  Res --> Out["Assets/Scripts/SymphonyFramework/*.cs"]
  Out --> Asm["SymphonyFramework.Enum (片方向参照)"]
```

1. **元の設定が変わると自動で再生成します**（シーン・タグ・レイヤーは個別に自動更新を止められます）。
2. **`SceneListEnum` の値は Build Settings の登録順です。**
3. **予約語（`class` / `int` 等）は除外せず `@` を付けて残します**（シーン追加だけで消える事故を防ぐため）。

## 機能一覧

| ID | 生成物 | 生成元 |
| --- | --- | --- |
| ENUM-01 | `SceneListEnum.cs` | Build Settings のシーン一覧（**登録順が値になる**） |
| ENUM-02 | `TagsEnum.cs` | `ProjectSettings/TagManager.asset` のタグ |
| ENUM-03 | `LayersEnum.cs` | 同上のレイヤー（フラグ enum） |
| ENUM-04 | `AudioGroupTypeEnum.cs` | `AudioConfig` のグループ名 |
| ENUM-05 | `SymphonyFramework.Enum.asmdef` | 上記を含むアセンブリ |

## 実践レシピ

### `SceneListEnum` と `AudioGroupTypeEnum` をそのまま API へ渡す

```csharp
using SymphonyFramework.AttaccaModule;
using SymphonyFramework.Enum;
using SymphonyFramework.SonorityModule;
using UnityEngine;

public sealed class TitleEntry : MonoBehaviour
{
    public async void OnStartPressed()
    {
        AudioSource se = Sonority.GetSource(nameof(AudioGroupTypeEnum.SE));
        se.Play();

        await Attacca.LoadAsync(SceneListEnum.Game.ToString());
    }
}
```

## APIリファレンス

| 型 | メンバー | 説明 |
| --- | --- | --- |
| `AutoEnumGenerator` | `SceneListEnumGenerate()` / `TagsEnumGenerate()` / `LayersEnumGenerate()` / `AudioEnumGenerate()` | 各 enum を手動再生成 |
| `EnumGenerator` | `EnumGenerate(string[] strings, string fileName, bool flag = false)` | 任意配列から enum 生成 |
| `EnumGenerator` | `GetEnumFilePath(string fileName)` | 出力先パスを取得 |
| `CommandLine` | `GenerateEnums()` | CI など画面なし実行（[コマンドラインからの実行](../EditorTools.md#コマンドラインからの実行)） |
| `AutoEnumGeneratorConfig` | `AutoSceneListUpdate`, `AutoTagsUpdate`, `AutoLayerUpdate` | 自動更新有効フラグ |

:::details 列挙子名の解決ルール
| 候補 | 生成される列挙子 | 備考 |
| --- | --- | --- |
| `Title` | `Title` | そのまま |
| `class`、`int` など予約語 | `@class`、`@int` | `@` を前置してエスケープ（消えない） |
| `var`、`value`、`record` など文脈キーワード | `var`、`value`、`record` | そのまま |
| `1st Scene` など識別子不可 | 生成されない | 警告を出して除外 |
| `value__` | 生成されない | コンパイラ予約名 |
:::

## Editor機能

- 手動生成: `Symphony Administrator > Auto Enum Generator` パネル
- 補助メニュー: `Tools > SymphonyFramework > Debug > CreateResourcesFolder`（通常は自動生成に任せる）

![Symphony Administrator の Auto Enum Generator パネル](../Images/autoenum/admin-panel.png)

> [!WARNING]
> **生成された `.cs` ファイルを手で編集しないでください。** 次回の再生成で上書きされます。

- `SymphonyFramework.Enum` が `SymphonyFramework` を参照する片方向構成です（フレームワーク本体は `Enum` を参照しません）。

## 確かめ方

- Build Settings へシーンを追加後、`SceneListEnum.cs` に列挙子が増えていることを確認する。
- 増えない場合は自動更新フラグと Console 警告を確認し、パネルから手動再生成する。

## 関連

- [Project Structure Tools](./ProjectStructureTools.md)
- [EditorTools.md](../EditorTools.md)
- [Architecture.md](../Architecture.md)
- [CHANGELOG.md](../../CHANGELOG.md)
