# Asset Store Tools Packager

Asset Store Tools配下のフォルダをパッケージ化し、別プロジェクトへの差分インポートを補助します。

## 目的と範囲

Asset Storeで購入したアセットを、複数のプロジェクトで同じ版にそろえて使えるようにします。

- **すること**: フォルダごとの`.unitypackage`出力、出力手順（パイプライン）の組み替え、リビジョンの記録と、更新されたパッケージだけの取り込み
- **しないこと**: パイプラインの自動生成、Asset Storeへのアップロード、統合パッケージ（Combine）の差分取り込み

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | `SymphonyFramework.Editor` |
| 主な公開型 | `AssetStoreToolsPackager` / `AssetStoreToolsPackagerData` / `AssetStoreToolsPackagePipeline` / `AssetStoreToolsPackageStepStrategy` |
| メニューパス | `Tools > SymphonyFramework > ExportAssetStoreToolsFolder` |
| 設定の保存先 | `ProjectSettings/Packages/symphonyframework/AssetStoreToolsPackagerData.asset` / `<Asset Store Tools Path>/PackagerConfig.json` |

## 仕組みの要点

1. **「どこにあるか」と「どう出すか」はProject Settings、「何を詰めるか」は`PackagerConfig.json`に書きます。** `PackagerConfig.json`は`Assets/`配下にあり、利用側のリポジトリで版管理します。
2. **出力は、確認ウィンドウで中身を見てから実行します。** パイプラインの手順は「全手順の`Plan`」→「全手順の`Execute`」の順に走り、絞り込みは出力より先に効きます。
3. **取り込みはリビジョンの比較で選びます。** 出力側の`PackageManifest.json`と、ローカルの`ExportedVersion.json`を突き合わせ、更新されたものだけを既定で選びます。

## 機能一覧

| ID | 機能 | 入口 | 結果 |
| --- | --- | --- | --- |
| ASTP-01 | 出力 | Packagerウィンドウの Export タブ | 選んだフォルダを`.unitypackage`にする |
| ASTP-02 | パイプラインの作成 | `Create Default Pipeline`、`Assets > Create > SymphonyFramework > Asset Store Tools Package Pipeline` | 出力手順のアセットを作る |
| ASTP-03 | 自作の手順 | `AssetStoreToolsPackageStepStrategy`を継承 | パイプラインへ手順を足す |
| ASTP-04 | コードからの出力 | `AssetStoreToolsPackager.Export(string[], AssetStoreToolsPackagePipeline)` | Project Settingsへのアサインなしで出力する |
| ASTP-05 | 差分の取り込み | Packagerウィンドウの Import タブ | `New`と`Updated`だけを既定で選んで取り込む |
| ASTP-06 | リビジョンの記録 | 自動 | 対象フォルダの変更を検知してリビジョンを加算する |

## Editor機能

### Asset Store Tools Packager設定

Packagerが使う入出力パスと、パッケージへ何を詰めるかの設定です。

**入口**: `Project Settings > SymphonyFramework > Asset Store Tools Packager`

**項目**:

| 項目 | 内容 | 保存先 |
| --- | --- | --- |
| Asset Store Tools Path | パッケージ化の対象となるフォルダ。既定は `Assets/AssetStoreTools` | `ProjectSettings/Packages/symphonyframework/AssetStoreToolsPackagerData.asset` |
| Exported Packages Path | 出力先フォルダ。既定は `ExportedPackages` | 同上 |
| Export Pipelines | Packagerウィンドウで選べる出力パイプライン | 同上 |
| Ignored Directories | パッケージ対象から除外するフォルダ名 | `<Asset Store Tools Path>/PackagerConfig.json` |
| Force Include Extensions | 依存関係に載らなくても必ず含める拡張子 | 同上 |

**Export Pipelines**:

- `Create Default Pipeline` を押すと、`Singles → Used Dependencies → Create ZIP` のテンプレートを `Assets/Editor/SymphonyFramework/Configs/` へ生成してアサインします。**同名のアセットがある場合は上書きせず別名で作ります。**
- `Add` で空の要素を足し、既存のパイプラインアセットをアサインできます。
- **パイプラインは自動生成しません。** 利用側のリポジトリへ意図しないアセットを増やさないためで、Runtimeの設定アセットが自動生成されるのは Framework の動作に必須だからです。パイプラインは「使う人が構成するもの」です。
- パス項目と同じく、**変更した時点で保存します。** `PackagerConfig.json` のような `Save` / `Reload` はありません。

**注意点**:

- `Asset Store Tools Path` を変更しても `PackagerConfig.json` は自動で読み直されません。`Reload` ボタンで明示的に読み込んでください。入力途中のパスごとに設定ファイルを生成しないための仕様です。
- `Force Include Extensions` の既定値には `.cs` / `.asmdef` / `.asmref` と、ネイティブプラグインのバイナリ（`.dll` / `.so` / `.a` / `.dylib` / `.aar` / `.bundle` / `.framework` / `.jslib`）が入っています。`.asmdef` と `.asmref` はUnityの依存関係グラフに載らないため、ここに無いとパッケージから落ちます。

### Asset Store Tools Packager

`Asset Store Tools Path` 配下の各フォルダを `.unitypackage` として出力します。Asset Store由来のアセットを別プロジェクトへ持ち込むためのツールです。

**入口**: `Tools > SymphonyFramework > ExportAssetStoreToolsFolder`

ウィンドウは **Export** と **Import** の2タブです。Export で `.unitypackage` を出力し、Import で別プロジェクトの出力物のうち更新されたものだけを取り込みます。

#### Export タブ

**操作**:

1. 出力するフォルダをチェックボックスで選ぶ。`PackagerConfig.json` の `Ignored Directories` に入っているフォルダは `(Ignored)` と表示され、選択できません
2. `Export Pipeline` で出力手順を選ぶ。選択肢は Project Settings の `Export Pipelines` にアサインしたアセットで、表示名はアセット名です
3. `Export Selected Directories` を押すと、**出力せずに確認ウィンドウが開きます。** パイプライン名、手順の並び、パッケージへ含まれるアセットの階層が表示されます
4. `Export` で実行、`Cancel` で中止

**出力先**: `<Exported Packages Path>/Export_AssetStoreToolsPackage_<日時>/`

出力が完了すると、Console の完了ログに従来の相対パスがリンクとして表示されます。リンクをクリックすると、OS のファイルブラウザーで出力先フォルダを開けます。ウィンドウの Export タブに現れる `Open Export Folder` を押しても、直前の出力先を開けます。このボタンは、出力先のフォルダがある間だけ表示します。

**注意点**:

- **パイプラインが1つもアサインされていない場合、Export ボタンは表示されません。** `Open Project Settings` から設定画面へ移動し、`Create Default Pipeline` を押してください。
- Export タブへ切り替えたとき、パイプラインの一覧を読み直します。ウィンドウを開いたまま Project Settings を変更することがあるためです。反映されない場合は `Refresh` を押してください。
- **3.6.0 までの `Export Mode` / `Create ZIP File` / `Used Dependencies` は 3.7.0 で無くなりました。** 同じ内容は `Create Default Pipeline` が生成するテンプレートで表現されます（→[非推奨APIと削除予定](../Deprecations.md)）。

#### 出力手順のパイプライン

3.6.0 から、出力手順を順序付きの Strategy 列として組み替えられます。

**入口**: `Assets > Create > SymphonyFramework > Asset Store Tools Package Pipeline`、または `Project Settings > SymphonyFramework > Asset Store Tools Packager` の `Create Default Pipeline`

作成したアセットの `Steps` へ、サブクラスセレクターで手順を並べます。ウィンドウから選べるようにするには、Project Settings の `Export Pipelines` へアサインします。

| 手順 | 段階 | 役割 |
| --- | --- | --- |
| `AssetStoreToolsUsedDependenciesStrategy` | `Plan` | 使用中アセットと強制包含拡張子だけへ絞る |
| `AssetStoreToolsSinglePackageStrategy` | `Execute` | ディレクトリごとに出力し、`PackageManifest.json` を書く |
| `AssetStoreToolsCombinePackageStrategy` | `Execute` | 全ディレクトリを1つへまとめる |
| `AssetStoreToolsCreateZipStrategy` | `Execute` | 出力フォルダをZIP化する |

**実行順**: パイプライン全体で「全手順の `Plan`」→「全手順の `Execute`」の順に走り、各段階の中では並び順どおりに実行されます。**絞り込みは並びのどこにあっても出力より先に走ります。**

**注意点**:

- **`Execute` 段階の順序は利用者の責任です。** `AssetStoreToolsCreateZipStrategy` を出力より前へ置くと、空のフォルダを圧縮します。フレームワークは並べ替えません。確認ウィンドウが並び順をそのまま表示します。
- **`AssetStoreToolsCombinePackageStrategy` は差分インポートの対象になりません。** ディレクトリ単位で取り出せないためです。この手順だけのパイプラインでは `PackageManifest.json` が作られず、実行時に警告が出ます。
- **1つの手順が例外を投げても、記録して次の手順へ進みます。** 自作手順の失敗でフレームワーク側の出力まで止めないためです。
- コードから実行する場合は `AssetStoreToolsPackager.Export(string[], AssetStoreToolsPackagePipeline)` を呼びます。Project Settings へのアサインは不要です。

**自作の手順を追加する**: `AssetStoreToolsPackageStepStrategy` を継承し、`[Serializable]` を付けます。置き場は `SymphonyFramework.Editor` を参照する Editor 用 asmdef です。

```csharp
[Serializable]
public sealed class NotifyStrategy : AssetStoreToolsPackageStepStrategy
{
    public override string DisplayName => "Notify";

    // 別アセンブリからのオーバーライドは protected で宣言する。
    // protected internal のままではコンパイルエラー（CS0507）になる。
    protected override void Execute(AssetStoreToolsPackageExportContext context)
    {
        // context.ExportFullPath へ出力済み。
    }
}
```

出力対象を絞り込む手順は `Plan` をオーバーライドし、`plan.Entries` の各要素へ `FilterAssetPaths` を呼びます。**絞り込みしかできません。** 手順がアセットを追加できると、確認ウィンドウで提示した内容より多くのものが出力され得るためです。

#### Import タブ

出力済みパッケージのうち、**このプロジェクトで更新されたものだけ**を取り込みます。

**操作**:

1. `Select Folder` で、`PackageManifest.json` を含む取り込み元の出力済みフォルダを選ぶ。`Exported Packages Path` の外にコピーしたフォルダも指定できます
2. 一覧に各パッケージの状態とリビジョンの変化が出ます

    | 状態 | 意味 | 既定の選択 |
    | --- | --- | --- |
    | `New` | このプロジェクトへまだ導入されていない | 選択する |
    | `Updated` | 導入済みだが、出力側の方が新しい | 選択する |
    | `UpToDate` | リビジョンが一致している | 選択しない |
    | `Newer` | ローカルの方が新しい | **選択しない** |

3. `Select Updated` で `New` と `Updated` だけを選び直せます。`Deselect All` で全解除します
4. `Import Selected Packages` で選択したものを順に取り込みます

**判定のしかた**: 出力先フォルダの `PackageManifest.json` にあるリビジョンと、ローカルの `<Asset Store Tools Path>/<ディレクトリ>/ExportedVersion.json` のリビジョンを突き合わせます。ローカルにファイルが無ければ未導入（`New`）です。

**注意点**:

- **`Newer` は既定で選択しません。** ローカルの方が新しいものを取り込むと、意図しない巻き戻しになるためです。必要な場合は手で選んでください。
- `Exported Packages Path` はフォルダ選択画面の初期位置に使います。取り込み元はその配下に限定されません。
- `PackageManifest.json` が無い出力済みフォルダは取り込めません。統合パッケージ（`Combine`）だけで出力した場合がこれにあたります。
- 取り込むと、パッケージ同梱の `ExportedVersion.json` が更新され、次回の比較へ反映されます。

#### バージョンログ

どのパッケージが前回から変わったのかを判定するために、リビジョン番号を記録します。

| ファイル | 置き場 | 意味 | 誰が書くか |
| --- | --- | --- | --- |
| `PackageVersions.json` | `Asset Store Tools Path` 直下 | **このプロジェクトでの**各ディレクトリの現在リビジョン | ディレクトリ配下の変更を検知して自動で加算 |
| `ExportedVersion.json` | 各ディレクトリ直下 | **そのパッケージを出力した時点の**リビジョン | パッケージ出力時に生成し、パッケージへ同梱する |
| `PackageManifest.json` | 出力先フォルダ | その回に出力したパッケージ名とリビジョンの一覧 | パッケージ出力時に生成する |

2種類のログは意味が違います。`PackageVersions.json` は「編集の履歴」、`ExportedVersion.json` は「出荷時点のスナップショット」です。`ExportedVersion.json` はパッケージへ同梱されるため、**インポート先のプロジェクトでは「今そこに入っているパッケージのリビジョン」**を表します。これと `PackageManifest.json` を突き合わせれば、インポートが必要なパッケージだけを判別できます。

**リビジョンの加算**: 対象ディレクトリ配下のアセットの変更を検知して加算します。続けて起きた変更は、まとめて1回だけ書き出します。

**注意点**:

- **`PackageVersions.json` と `ExportedVersion.json` は版管理へ含めてください。** インポート先での比較に使います。
- リビジョンは「実際には変わっていないのに増える」ことがあります。Unityが再インポートしただけでも加算されるためです。これは**不要なインポートが1回余分に起きる方向**の誤りで、「変わったのに増えない」逆方向の誤りは起きません。
- **`AssetStoreToolsCombinePackageStrategy` のみで出力したパッケージは差分インポートの対象になりません。** ディレクトリ単位で取り出せず、`PackageManifest.json` も出力されないためです。差分運用する場合は `AssetStoreToolsSinglePackageStrategy` を使用してください。
- リビジョンを手で編集する場合、負の値は0として扱われます。

## APIリファレンス

名前空間: `SymphonyFramework.Editor`

| 型 | メンバー | 説明 |
| --- | --- | --- |
| `AssetStoreToolsPackager` | `ExportAssetStoreToolsFolder()` | Packagerウィンドウを開く |
| `AssetStoreToolsPackager` | `GetPackageDirectories() -> IReadOnlyList<PackageDirectoryInfo>` | 設定配下の対象フォルダ情報一覧を取得する |
| `AssetStoreToolsPackager` | `Export(string[] directories, AssetStoreToolsPackagePipeline pipeline)` | 指定フォルダとパイプラインでコードから出力を実行する |
| `AssetStoreToolsPackageExportContext` | `ReportFailure(string message)` / `Failures` | 自作手順の失敗を記録する。後続の手順は止めず、コマンドラインからの出力は失敗として終わる |
| `CommandLine` | `ExportPackages()` / `ImportPackages()` | 画面なしで出力・取り込みを行う（[コマンドラインからの実行](../EditorTools.md#コマンドラインからの実行)） |
| `AssetStoreToolsPackageStepStrategy` | `Plan(plan)` / `Execute(context)` / `DisplayName` | 自作パイプライン手順を実装するための基底クラス |

#### 出力全般の注意点

- 確認ウィンドウで「（対象アセットなし）」と表示されたフォルダは、出力時に警告になります。`Used Dependencies` を有効にしていて、そのフォルダのアセットがプロジェクト内で1つも使われていない場合に起きます。
- `Used Dependencies` は `AssetDatabase.GetDependencies` で依存関係を追います。この依存関係グラフに載らないファイル（`.asmdef` など）は `Force Include Extensions` で補います。
- `.bundle` と `.framework` はUnityが単一アセットとして扱うため、フォルダに見えても中身のファイルではなくフォルダごと出力されます。

## 確かめ方

- 出力後、Consoleの完了ログのリンクから出力先を開き、フォルダごとの`.unitypackage`と`PackageManifest.json`があることを見る。
- 取り込み側のプロジェクトでImportタブを開き、変えたパッケージだけが`Updated`になっていることを見る。

## 関連

- [Inspector属性](./InspectorAttributes.md)
- [EditorTools.md](../EditorTools.md)
- [Deprecations.md](../Deprecations.md)
- [CHANGELOG.md](../../CHANGELOG.md)
