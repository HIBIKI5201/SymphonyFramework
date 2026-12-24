# Project Structure Tools

プロジェクトのフォルダ構成、Assembly Definition、推奨Unityパッケージの導入を補助します。

## 目的と範囲

新しいプロジェクトを始めるときの雛形づくりを、手作業なしで済ませられるようにします。

- **すること**: 定義ファイルに従ったフォルダの生成、asmdefの生成とGUID参照の追加、推奨パッケージの不足の確認と導入
- **しないこと**: 既存のフォルダやasmdefの上書き、利用者が求めていないパッケージの導入

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | `SymphonyFramework.Editor` |
| 主な公開型 | `FolderGenerator` / `AssemblyGenerator` / `AssemblyDefinitionData` / `PackageLoader` |
| メニューパス | `Tools > SymphonyFramework > FolderGenerator` / `PackageLoader` |
| 設定の保存先 | `FolderStructure.md` / `PackageList.txt`。Assembly Definitionは指定パスへ生成 |

## 機能一覧

| ID | 機能 | 入口 | 結果 |
| --- | --- | --- | --- |
| PST-01 | フォルダの生成 | `Tools > SymphonyFramework > FolderGenerator` | `FolderStructure.md` の構成を `Assets/` に作る。既存のフォルダは作り直さない |
| PST-02 | asmdefの生成 | 他のEditor機能から呼ばれる（メニューなし） | 無いasmdefだけを作り、参照を重複なく足す |
| PST-03 | 推奨パッケージの導入 | `Tools > SymphonyFramework > PackageLoader` | 不足分をダイアログで確かめてから導入する |

## Editor機能

### FolderGenerator

Markdownで定義したフォルダ構成を `Assets/` 配下へ生成します。プロジェクト開始時の雛形づくりに使います。

**入口**: `Tools > SymphonyFramework > FolderGenerator`

**定義ファイル**: `<Frameworkルート>/Editor/Generator/FolderGenerate/FolderStructure.md`

既に存在するフォルダは作り直しません。生成したフォルダはダイアログとConsoleに一覧で出ます。

### AssemblyGenerator

Assembly Definition（`.asmdef`）の生成と、既存asmdefへのGUID参照追加を行います。

**入口**: メニューはありません。Frameworkの初期設定など、他のEditor機能から呼ばれます。

**注意点**:

- 既に存在する `.asmdef` は上書きしません。
- 参照の追加はGUID重複を避けます。同じ参照を二重に追加しません。

### PackageLoader

Frameworkが推奨するUnity公式パッケージの導入状況を確認し、不足分の導入をダイアログで確認します。

**入口**: `Tools > SymphonyFramework > PackageLoader`

**対象パッケージの定義**: `<Frameworkルート>/Editor/PackageLoader/PackageList.txt`（1行1パッケージ）

**注意点**:

- Package Managerの初期化が終わっていない場合は何もしません。
- メニューからの導入は、利用者の確認を経てから実行されます。確認なしで導入するのは、`CommandLine.InstallPackages` を明示的に実行したときだけです。

## 実践レシピ

### Editor拡張から asmdef と参照を自動構成する

独自ツールで生成したスクリプトフォルダに対して `AssemblyGenerator` を呼ぶと、既存の `.asmdef` を壊さずにアセンブリ定義とGUID参照を追加できます。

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
        const string frameworkAsmdef = "Packages/com.hibiki5201.symphonyframework/Runtime/SymphonyFramework.asmdef";

        AssemblyGenerator.GenerateAssembly(gameAsmdef, data);
        AssemblyGenerator.AddAsssemblyReference(gameAsmdef, frameworkAsmdef);
    }
}
#endif
```

## APIリファレンス

名前空間: `SymphonyFramework.Editor`

| 型 | メンバー | 説明 |
| --- | --- | --- |
| `FolderGenerator` | `GenerateFolder()` | `FolderStructure.md` に沿って `Assets/` 配下にフォルダを生成する |
| `FolderGenerator` | `LoadFolderPaths(string markdownPath)` | Markdownの定義ファイルからフォルダパス一覧を読み込む |
| `AssemblyGenerator` | `GenerateAssembly(string path, AssemblyDefinitionData data)` | 指定パスに `.asmdef` を生成する（既存時は上書きしない） |
| `AssemblyGenerator` | `AddAsssemblyReference(string mainAsmdefPath, string targetAsmdefPath)` | GUID重複を避けてアセンブリ参照を追加する |
| `AssemblyGenerator` | `RemoveAssemblyReference(string mainAsmdefPath, string targetAsmdefPath)` | 指定したアセンブリ参照を削除する |
| `AssemblyDefinitionData` | `name`, `rootNamespace`, `references`, `includePlatforms`, `excludePlatforms`, `allowUnsafeCode`, `overrideReferences`, `precompiledReferences`, `autoReferenced`, `defineConstraints`, `versionDefines`, `noEngineReferences`, `platforms` | `.asmdef` 生成用の設定データ |
| `PackageLoader` | `Tools > SymphonyFramework > PackageLoader` | `PackageList.txt` に記載された推奨パッケージを確認・導入する |

CIなどから画面なしで実行する場合は、`CommandLine.GenerateFolders` と `CommandLine.InstallPackages` を使います（[コマンドラインからの実行](../EditorTools.md#コマンドラインからの実行)）。

## 確かめ方

- FolderGeneratorの実行後、ダイアログとConsoleに出た一覧のフォルダが `Assets/` にあることを見る。
- `PackageLoader` の実行後、Package Managerで対象パッケージが導入済みになっていることを見る。

## 関連

- [AutoEnumGenerator](./AutoEnumGenerator.md)
- [EditorTools.md](../EditorTools.md)
- [Architecture.md](../Architecture.md)
- [CHANGELOG.md](../../CHANGELOG.md)
