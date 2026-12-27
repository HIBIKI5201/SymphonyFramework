# Asset Store Tools Packager

Asset Store Tools 配下のフォルダを `.unitypackage` 化し、別プロジェクトへの**リビジョン比較による差分インポート**を補助する Editor ツールです。

## 解決する課題と Before / After

複数プロジェクトで共通アセット（購入アセット等）を管理していると、「どれが更新されたか分からない」「全部再インポートしてローカルより古い版へ巻き戻してしまった」「`.asmdef` が依存漏れで欠けた」といった問題が起きます。本ツールは **パイプライン出力＋リビジョンmanifest比較** で差分運用を安全にします。

:::tabs
:::tab After（Asset Store Tools Packager）
- `Create Default Pipeline` で `Singles → Used Dependencies → Create ZIP` を即構成
- 出力時に `PackageManifest.json` と `ExportedVersion.json` を自動生成
- Import タブで `New` / `Updated` のみ自動選択（`Newer` は巻き戻し防止で未選択）
:::tab Before（手作業の .unitypackage 出力・取込）
- フォルダごとの更新有無を人間が記憶して管理する
- 依存グラフに載らない `.asmdef` やネイティブプラグインの漏れを手作業確認
- 古い版で上書きしてしまう事故が起きる
:::

- **すること**: フォルダごとの `.unitypackage` 出力、順序付き出力パイプライン、リビジョン記録、更新分だけの差分インポート
- **しないこと**: パイプライン自動生成、Asset Store へのアップロード、統合パッケージ（`Combine`）の差分取り込み

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | `SymphonyFramework.Editor` |
| 主な公開型 | `AssetStoreToolsPackager` / `AssetStoreToolsPackagerData` / `AssetStoreToolsPackagePipeline` / `AssetStoreToolsPackageStepStrategy` |
| メニューパス | `Tools > SymphonyFramework > ExportAssetStoreToolsFolder` |
| 設定の保存先 | `ProjectSettings/Packages/symphonyframework/AssetStoreToolsPackagerData.asset` / `<Asset Store Tools Path>/PackagerConfig.json` |

## 仕組みとパイプライン・差分 Import フロー

```mermaid
flowchart LR
  subgraph Export["Export (全 Plan → 全 Execute)"]
    P1["Plan: UsedDependencies (絞込)"] --> E1["Execute: SinglePackage (.unitypackage + Manifest)"]
    E1 --> E2["Execute: CreateZip"]
  end
  subgraph Import["Import (リビジョン比較)"]
    M["PackageManifest.json"] --> Cmp["ローカル ExportedVersion.json と比較"]
    Cmp --> NewUpd["New / Updated (既定 ON)"]
    Cmp --> SameNew["UpToDate / Newer (既定 OFF)"]
  end
  Export --> Import
```

1. **「場所と手順」は Project Settings、「何を詰めるか」は `PackagerConfig.json` に分離します。**
2. **パイプラインは全手順の `Plan`（絞り込み）→ 全手順の `Execute`（出力）の順で走ります。**
3. **Import タブは `PackageManifest.json` とローカルの `ExportedVersion.json` を突き合わせて更新有無を判定します。**

## 機能一覧

| ID | 機能 | 入口 | 結果 |
| --- | --- | --- | --- |
| ASTP-01 | 出力 | Packager ウィンドウの `Export` タブ | 選んだフォルダを `.unitypackage` 化 |
| ASTP-02 | パイプライン作成 | `Create Default Pipeline` / `Assets > Create` | 出力手順アセットを作成 |
| ASTP-03 | 自作の手順 | `AssetStoreToolsPackageStepStrategy` 継承 | パイプラインへ手順を追加 |
| ASTP-04 | コードからの出力 | `AssetStoreToolsPackager.Export(dirs, pipeline)` | 設定アサインなしで実行 |
| ASTP-05 | 差分取り込み | Packager ウィンドウの `Import` タブ | `New` / `Updated` だけ既定選択して取込 |
| ASTP-06 | リビジョン記録 | 自動 | 変更検知してリビジョン加算 |

## Editor機能

### Asset Store Tools Packager設定

**入口**: `Project Settings > SymphonyFramework > Asset Store Tools Packager`

- `Asset Store Tools Path`（既定 `Assets/AssetStoreTools`） / `Exported Packages Path`（既定 `ExportedPackages`） / `Export Pipelines`
- `Create Default Pipeline` で `Singles → Used Dependencies → Create ZIP` のテンプレートを作成してアサインできます。
- `PackagerConfig.json` に `Ignored Directories` と `Force Include Extensions`（既定で `.cs` / `.asmdef` / `.asmref` / ネイティブバイナリを含む）を保存します。

> [!NOTE]
> `Asset Store Tools Path` を変えたときは **`Reload`** ボタンを押して `PackagerConfig.json` を明示的に読み直してください。

### Asset Store Tools Packager

**入口**: `Tools > SymphonyFramework > ExportAssetStoreToolsFolder`

#### Export タブ（出力手順）

1. 出力したいフォルダをチェックボックスで選ぶ（`Ignored Directories` は `(Ignored)` で選択不可）。
2. `Export Pipeline` を選ぶ（未設定の場合は `Open Project Settings` → `Create Default Pipeline`）。
3. `Export Selected Directories` を押して確認ウィンドウでパイプライン順と対象アセット階層を確認する。
4. `Export` を押して `<Exported Packages Path>/Export_AssetStoreToolsPackage_<日時>/` へ出力する。

![Asset Store Tools Packager の Export タブ](../Images/packager/export-tab.png)

#### 出力手順のパイプライン

**入口**: `Assets > Create > SymphonyFramework > Asset Store Tools Package Pipeline`

| 手順 | 段階 | 役割 |
| --- | --- | --- |
| `AssetStoreToolsUsedDependenciesStrategy` | `Plan` | 使用中アセットと強制包含拡張子へ絞り込む |
| `AssetStoreToolsSinglePackageStrategy` | `Execute` | ディレクトリごと出力＋`PackageManifest.json` 作成 |
| `AssetStoreToolsCombinePackageStrategy` | `Execute` | 全ディレクトリを 1 つへ統合（**差分 Import 非対応**） |
| `AssetStoreToolsCreateZipStrategy` | `Execute` | 出力フォルダを ZIP 化 |

> [!WARNING]
> **`Execute` 段階の順序は利用者の責任です。** `CreateZipStrategy` を出力手順より前へ置くと空フォルダを圧縮します。

#### Import タブ（差分取り込み）

1. `Select Folder` で `PackageManifest.json` を含む出力フォルダを選択。
2. 状態判定（`New` / `Updated` は既定 ON、`UpToDate` / `Newer` は既定 OFF）を確認。
3. `Import Selected Packages` で順に取り込む。

![Asset Store Tools Packager の Import タブ](../Images/packager/import-tab.png)

:::details バージョンログ 3 種・自作パイプライン手順コード例・出力前チェックリスト
| ファイル | 置き場 | 意味 |
| --- | --- | --- |
| `PackageVersions.json` | `Asset Store Tools Path` 直下 | 編集側プロジェクトの現在リビジョン（**版管理に含める**） |
| `ExportedVersion.json` | 各ディレクトリ直下 | 出荷時点・導入済みのリビジョン（**版管理に含める**） |
| `PackageManifest.json` | 出力先フォルダ | その回の出力一覧とリビジョン |

```csharp
[Serializable]
public sealed class NotifyStrategy : AssetStoreToolsPackageStepStrategy
{
    public override string DisplayName => "Notify";

    // 別アセンブリからは protected でオーバーライドする（protected internal は CS0507）
    protected override void Execute(AssetStoreToolsPackageExportContext context)
    {
        // context.ExportFullPath へ出力済み
    }
}
```

**出力前チェックリスト**:
- [ ] `Export Pipelines` が 1 つ以上アサインされており、`CreateZip` が最後になっている。
- [ ] 差分運用する場合は `AssetStoreToolsSinglePackageStrategy` を含めている。
- [ ] `Force Include Extensions` に必要な `.asmdef` / バイナリ拡張子が入っている。
- [ ] 確認ウィンドウで「（対象アセットなし）」警告が出ていない。
:::

## APIリファレンス

| 型 | メンバー | 説明 |
| --- | --- | --- |
| `AssetStoreToolsPackager` | `ExportAssetStoreToolsFolder()` | Packager ウィンドウを開く |
| `AssetStoreToolsPackager` | `GetPackageDirectories()` | 対象フォルダ情報一覧 |
| `AssetStoreToolsPackager` | `Export(string[] directories, AssetStoreToolsPackagePipeline pipeline)` | コードから出力実行 |
| `AssetStoreToolsPackageExportContext` | `ReportFailure(string)` / `Failures` | 自作手順の失敗記録 |
| `CommandLine` | `ExportPackages()` / `ImportPackages()` | CI 実行（[コマンドラインからの実行](../EditorTools.md#コマンドラインからの実行)） |
| `AssetStoreToolsPackageStepStrategy` | `Plan(plan)` / `Execute(context)` / `DisplayName` | 自作手順基底 |

## 確かめ方

- 出力後、Console 完了ログのリンクまたは `Open Export Folder` で `.unitypackage` と `PackageManifest.json` を確認する。
- 取込側プロジェクトの Import タブで、更新したものだけが `Updated` になることを確認する。

## 関連

- [Inspector属性](./InspectorAttributes.md)
- [EditorTools.md](../EditorTools.md)
- [Deprecations.md](../Deprecations.md)
- [CHANGELOG.md](../../CHANGELOG.md)
