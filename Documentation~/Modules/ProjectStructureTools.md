# Project Structure Tools

プロジェクトのフォルダ構成、Assembly Definition（`.asmdef`）、推奨 Unity パッケージの導入を自動補助する Editor ツール群です。

## 解決する課題と Before / After

新規プロジェクトの立ち上げたびに、`Arts/`・`Scripts/`・`Level/` などのフォルダを手作業で作り、`.asmdef` の GUID 参照をポチポチ足し、必要な公式パッケージを入れ直す作業は、チームごとに構成がブレる原因になります。`Project Structure Tools` はこれらを **再現可能な手順** に統一します。

:::tabs
:::tab After（Project Structure Tools）
```bash
# CI・セットアップスクリプトから一括実行も可能
Unity -batchmode -projectPath . -quit -logFile - \
  -executeMethod SymphonyFramework.Editor.CommandLine.GenerateFolders
```
- `Tools > SymphonyFramework > FolderGenerator` で標準フォルダ階層をワンクリック生成
- `AssemblyGenerator` が GUID 重複を避けて `.asmdef` を自動生成・参照追加
- `Tools > SymphonyFramework > PackageLoader` で推奨パッケージの不足をまとめて確認・導入
:::tab Before（手作業セットアップ）
- 開発者ごとに `Scripts` / `Script` / `Art` / `Arts` の名前が揺れる
- `.asmdef` の参照漏れ・重複編集でコンパイルエラーが頻発
- 推奨パッケージの入れ忘れをメンバー参加のたびに踏む
:::

- **すること**: 定義ファイルに従ったフォルダ生成、`.asmdef` 生成と GUID 参照追加、推奨パッケージの不足確認・導入
- **しないこと**: 既存フォルダ・既存 `.asmdef` の上書き、未承認パッケージの勝手な導入

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | `SymphonyFramework.Editor` |
| 主な公開型 | `FolderGenerator` / `AssemblyGenerator` / `AssemblyDefinitionData` / `PackageLoader` |
| メニューパス | `Tools > SymphonyFramework > FolderGenerator` / `PackageLoader` |
| 設定の保存先 | `FolderStructure.md` / `PackageList.txt` |

## 仕組みと導入ワークフロー

```mermaid
flowchart LR
  New["新規 Unity プロジェクト"] --> FG["FolderGenerator (FolderStructure.md)"]
  FG --> AG["AssemblyGenerator (GUID 参照・重複回避)"]
  AG --> PL["PackageLoader (PackageList.txt 不足導入)"]
  PL --> Ready["チーム共通の初期プロジェクト完成"]
```

## 機能一覧

| ID | 機能 | 入口 | 結果 |
| --- | --- | --- | --- |
| PST-01 | フォルダの生成 | `Tools > SymphonyFramework > FolderGenerator` | `FolderStructure.md` の構成を `Assets/` に作成（既存は維持） |
| PST-02 | asmdef の生成 | 他の Editor 機能から呼ばれる（メニューなし） | 無い `.asmdef` だけ作成し、参照を重複なく追加 |
| PST-03 | 推奨パッケージの導入 | `Tools > SymphonyFramework > PackageLoader` | 不足分をダイアログで確認してから導入 |

## Editor機能

### FolderGenerator

**入口**: `Tools > SymphonyFramework > FolderGenerator`（定義元: `<Frameworkルート>/Editor/Generator/FolderGenerate/FolderStructure.md`）

次の標準フォルダ階層のうち、まだ存在しないものだけを `Assets/` 配下へ作成します。

```text
Assets/
├─ Arts/
│  ├─ Animation/ (Clips, Controllers, Timelines)
│  ├─ Audio/
│  ├─ Models/
│  ├─ Sprites/
│  └─ Textures/
├─ AssetStoreTools/
├─ Editor/ (Scripts, Arts, Settings)
├─ Resources/
├─ ResourcesForAddressable/
├─ Level/ (Prefabs, Scenes)
├─ Scripts/ (Runtime, Develop, Shaders)
├─ Settings/
└─ StreamingAssets/
```

既存フォルダは作り直さず、作成されたフォルダ一覧がダイアログと Console に表示されます。

![FolderGenerator 実行後の Project ウィンドウ（生成フォルダ階層と enum ファイル）](../Images/pst/folder-generator-result.png)

### AssemblyGenerator

**入口**: メニューはありません（Framework の初期設定や独自 Editor ツールから呼び出します）。

- 既に存在する `.asmdef` は上書きしません。
- 参照追加時は GUID 重複を避け、安全に追記します。

### PackageLoader

**入口**: `Tools > SymphonyFramework > PackageLoader`（定義元: `<Frameworkルート>/Editor/PackageLoader/PackageList.txt`）

推奨パッケージの導入状況を確認し、不足分だけダイアログで確認して導入します（`CommandLine.InstallPackages` 実行時のみ確認なしで導入）。

## 実践レシピ

### Editor 拡張から `.asmdef` と参照を自動構成する

```csharp
#if UNITY_EDITOR
using SymphonyFramework.Editor;

public static class FeatureModuleSetup
{
    public static void EnsureGameRuntimeAssembly()
    {
        var data = new AssemblyDefinitionData
        {
            name = "Game.Runtime",
            rootNamespace = "Game.Runtime",
            autoReferenced = true
        };

        const string gameAsmdef = "Assets/Scripts/Game/Game.Runtime.asmdef";
        const string frameworkAsmdef = "Packages/symphonyframework/Runtime/SymphonyFramework.asmdef";

        AssemblyGenerator.GenerateAssembly(gameAsmdef, data);
        AssemblyGenerator.AddAsssemblyReference(gameAsmdef, frameworkAsmdef);
    }
}
#endif
```

### チーム開発での初期セットアップ手順

1. リポジトリ作成直後に `FolderGenerator` を実行し、空フォルダ構成（または `.gitkeep`）を初回コミットする。
2. `PackageLoader` を実行して必須・推奨パッケージを揃え、`Packages/manifest.json` と `packages-lock.json` をコミットする。
3. 自動生成 Enum を使うアセンブリ構成は `AssemblyGenerator` / `AutoEnumGenerator` に任せて手編集を避ける。

## APIリファレンス

| 型 | メンバー | 説明 |
| --- | --- | --- |
| `FolderGenerator` | `GenerateFolder()` | `FolderStructure.md` に沿って `Assets/` 配下へ生成 |
| `FolderGenerator` | `LoadFolderPaths(string markdownPath)` | 定義 Markdown からパス一覧を読み込む |
| `AssemblyGenerator` | `GenerateAssembly(string path, AssemblyDefinitionData data)` | `.asmdef` 生成（既存時は上書きしない） |
| `AssemblyGenerator` | `AddAsssemblyReference(string mainAsmdefPath, string targetAsmdefPath)` | GUID 重複を避けて参照追加 |
| `AssemblyGenerator` | `RemoveAssemblyReference(string mainAsmdefPath, string targetAsmdefPath)` | 指定参照を削除 |
| `AssemblyDefinitionData` | `name`, `rootNamespace`, `references`, `includePlatforms`, `excludePlatforms`, `allowUnsafeCode`, `overrideReferences`, `precompiledReferences`, `autoReferenced`, `defineConstraints`, `versionDefines`, `noEngineReferences`, `platforms` | `.asmdef` 生成設定 |
| `PackageLoader` | `Tools > SymphonyFramework > PackageLoader` | `PackageList.txt` の推奨パッケージ確認・導入 |

CI からは `CommandLine.GenerateFolders` / `CommandLine.InstallPackages` を利用できます（[コマンドラインからの実行](../EditorTools.md#コマンドラインからの実行)）。

## 確かめ方

- `FolderGenerator` 実行後、ダイアログと Console に表示されたフォルダが `Assets/` 配下に存在することを確認する。
- `PackageLoader` 実行後、Package Manager で対象パッケージが導入済みであることを確認する。

## 関連

- [AutoEnumGenerator](./AutoEnumGenerator.md)
- [EditorTools.md](../EditorTools.md)
- [Architecture.md](../Architecture.md)
- [CHANGELOG.md](../../CHANGELOG.md)
