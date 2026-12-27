# Editor機能

Symphony Framework が提供する Editor 拡張の索引です。モジュールごとの詳細は [Modules/](./Modules/) を、アセンブリ構成と初期化順は [Architecture.md](./Architecture.md) を参照してください。

ほとんどの Editor 機能は GUI 操作を入口としますが、CI から画面なしで実行する方法は [コマンドラインからの実行](#コマンドラインからの実行) にまとめています。

## 一覧

メニューの基準パスは `Tools/SymphonyFramework/`、ウィンドウは `Window/SymphonyFramework/`、Project Settings は `SymphonyFramework` です。

| 機能 | 入口 |
| --- | --- |
| [メインツールバー拡張](#メインツールバー拡張) | Main Toolbar の音符アイコン付き `Symphony Framework` プルダウン |
| [セットアップ](#セットアップ) | `Window > SymphonyFramework > Setup`。新規導入時は自動で開く |
| [Symphony Administrator](#symphony-administrator) | `Window > SymphonyFramework > Symphony Administrator` |
| [ドキュメント表示](#ドキュメント表示) | `Window > SymphonyFramework > Documentation`、各 Project Settings 画面の `ドキュメント` |
| [Framework設定](#framework設定) | `Project Settings > SymphonyFramework` |
| [Manuscript設定](./Modules/Manuscript.md#editor機能) | `Project Settings > SymphonyFramework > Manuscript` |
| [Asset Store Tools Packager設定](./Modules/AssetStoreToolsPackager.md#asset-store-tools-packager設定) | `Project Settings > SymphonyFramework > Asset Store Tools Packager` |
| [Asset Store Tools Packager](./Modules/AssetStoreToolsPackager.md#asset-store-tools-packager) | `Tools > SymphonyFramework > ExportAssetStoreToolsFolder`。出力完了ログのリンクから出力先を開ける |
| [出力手順のパイプライン](./Modules/AssetStoreToolsPackager.md#出力手順のパイプライン) | `Assets > Create > SymphonyFramework > Asset Store Tools Package Pipeline` |
| [AutoEnumGenerator](./Modules/AutoEnumGenerator.md) | 自動実行。手動生成は Symphony Administrator から |
| [FolderGenerator](./Modules/ProjectStructureTools.md#foldergenerator) | `Tools > SymphonyFramework > FolderGenerator` |
| [AssemblyGenerator](./Modules/ProjectStructureTools.md#assemblygenerator) | メニューなし。他の Editor 機能から呼ばれる |
| [PackageLoader](./Modules/ProjectStructureTools.md#packageloader) | `Tools > SymphonyFramework > PackageLoader` |
| [HUD](./Modules/Debug.md#editor機能) | `Shift + D + P`、`Tools > SymphonyFramework > HUD > Show` / `Hide` |
| [ログのファイル出力](./Modules/Debug.md#editor機能) | 自動実行 |
| [McpTools](./Modules/Debug.md#機能一覧) | メニューなし。外部ツールから呼ぶ |
| [アセット保護](#アセット保護) | 自動実行。強さは `Project Settings > SymphonyFramework` |
| [ポーズカテゴリーの生成](./Modules/Fermata.md#ポーズカテゴリーの生成) | `Project Settings > SymphonyFramework > Fermata`。設定した名前から `IPausable` を継承した空 interface を生成 |
| [Build Validation](./Modules/BuildValidation.md) | `Project Settings > SymphonyFramework > Build Validation`、`Tools > SymphonyFramework > Build Validation > Validate UXML Dependencies` / `Validate Fonts` |
| [Suiteの依存検証](./Modules/Suite.md#editor機能) | `SuiteAsset` の Inspector。依存グラフの検証結果と実行層を表示 |
| [Inspector属性](./Modules/InspectorAttributes.md#editor機能) | 利用側のフィールドへ属性を付ける |
| [6.x 旧名の書き換え](./Migration7.md#旧名の書き換えツール) | `Tools > SymphonyFramework > Migrate 6.x Names`。6.x の型名・`using` を一括更新 |
| [Addressablesへの自動登録](#addressablesへの自動登録) | `Project Settings > SymphonyFramework > Addressable Registration`。有効にすると自動実行 |
| [コマンドラインからの実行](#コマンドラインからの実行) | Unity の起動引数 `-executeMethod SymphonyFramework.Editor.CommandLine.<メソッド名>` |
| [設定アセットの自動生成](#設定アセットの自動生成) | 自動実行 |
| [Editorの初期化](#editorの初期化) | 自動実行 |

:::details 設定ファイルの置き場と版管理の可否
| ファイル | 内容 | 版管理 |
| --- | --- | --- |
| `ProjectSettings/Packages/symphonyframework/AutoEnumGeneratorConfig.asset` | enum 自動生成の有効・無効 | 含める（プロジェクト共有） |
| `ProjectSettings/Packages/symphonyframework/BuildValidationConfig.asset` | ビルド前検証の設定 | 含める（プロジェクト共有） |
| `ProjectSettings/Packages/symphonyframework/AssetStoreToolsPackagerData.asset` | Packager の入出力パス | 含める（プロジェクト共有） |
| `Assets/Settings/SymphonyFramework/FeatureConfig.asset` | 初期化する Runtime モジュールの選択と完了印 | 含める（プロジェクト共有） |
| `UserSettings/SymphonyFramework/UserSettingConfig.asset` | アセット保護・Partitura ログ・Manuscript 持ち越し | **含めない（開発者ごと）** |
| `Assets/Settings/SymphonyFramework/*.asset` | `SceneLoadConfig` / `AudioConfig` / `SaveDataConfig` / `DebugHUDConfig` | 含める |
| `ProjectSettings/Packages/symphonyframework/AddressableRegistrationConfig.asset` | Addressables 自動登録対象 | 含める（プロジェクト共有） |
| `<Asset Store Tools Path>/PackagerConfig.json` | 除外フォルダと強制包含拡張子 | 含める |
| `<Asset Store Tools Path>/PackageVersions.json` | ディレクトリごとの現在リビジョン | 含める |
| `<Asset Store Tools Path>/<ディレクトリ>/ExportedVersion.json` | 出力時点のリビジョン | 含める |
| `Library/SymphonyFramework/Cache/Log.txt` | `Logger` の出力 | **含めない（生成物）** |
:::

> [!WARNING]
> **`UserSettings/` 配下と `Library/SymphonyFramework/Cache/` は個人設定・生成物です。** Git 等の版管理へ含めると他メンバーの環境を上書きします。

---

## メインツールバー拡張

Unity 6000.3 以降の公式 Main Toolbar API を使用し、日常的な Editor 操作を音符アイコン付き `Symphony Framework` プルダウンへまとめます。

- **`Scene Init`**: 次回の Play Mode 開始時に初期シーン処理を実行するか切り替えます（`SceneLoadConfig.asset` を更新）。

---

## セットアップ

新しく導入したプロジェクトは **全ての機能が無効** で始まり、`Window > SymphonyFramework > Setup` で ON にした機能だけが動きます。

![Window > SymphonyFramework > Setup ウィンドウ](./Images/quickstart/setup-window.png)

> [!IMPORTANT]
> `適用して閉じる` を押すまで設定は保存されません。押さずに閉じた場合、次回 Editor 起動時に再度自動で開きます。

| 区分 | 機能 | OFF のとき |
| --- | --- | --- |
| Runtime モジュール | Manuscript / Fermata / Partitura / Attacca（Suite 含む） / Sonority / Debug HUD | 初期化しない。公開 API は `NotInitializedException`（Try 系は失敗を返す） |
| Editor 機能 | Auto Enum Generator | 初回生成と自動更新を行わない |
| Editor 機能 | Build Validation | ビルド前の検証を行わない |

- 7.0.0 以前からの更新では全機能 ON の `FeatureConfig.asset` が作られ、ウィンドウは開きません。
- `Tween.PausableTweening` は Fermata を参照するため、Fermata が OFF だと `NotInitializedException` になります。
- バッチモード（CI）ではウィンドウを開きません。

---

## Symphony Administrator

Framework の各サブシステムの状態を 1 つのウィンドウで確認する管理パネルです（`Window > SymphonyFramework > Symphony Administrator`）。

```mermaid
flowchart TB
  Admin["Symphony Administrator"]
  Admin --> RT["ランタイムタブ (Play Mode 監視)"]
  Admin --> ED["エディタタブ (構成・ログ確認)"]
  RT --> P1["Fermata / Partitura / Attacca(Suite) / Manuscript / Sonority / Debug HUD"]
  ED --> P2["Features / Auto Enum / Build Validation / Asset Protection / Packager / Log"]
```

| カテゴリー | パネル | 内容 | `設定を開く` の移動先 |
| --- | --- | --- | --- |
| ランタイム | Fermata | ポーズ状態の確認と切り替え | `Project Settings > SymphonyFramework > Fermata` |
| ランタイム | Partitura | 登録済みインスタンスの一覧と状態 | `Project Settings > SymphonyFramework`（ログ設定） |
| ランタイム | Attacca | ロード済みシーン・進行中ロード・Stretto・Suite | `SceneLoadConfig` アセット |
| ランタイム | Manuscript | 全対応型・接続状態・非接続編集 | `Project Settings > SymphonyFramework > Manuscript` |
| ランタイム | Sonority | 登録グループと現在音量（dB） | `AudioConfig` アセット |
| ランタイム | Debug HUD | 初期化・利用可否・表示切替 | `Project Settings > SymphonyFramework`（Shortcut） |
| エディタ | Features | 有効モジュール状態・セットアップ起動 | `Project Settings > SymphonyFramework` |
| エディタ | Auto Enum Generator | 手動生成ボタンと自動生成設定 | パネル内で設定 |
| エディタ | Build Validation | ビルド時検証状態と手動実行 | `Project Settings > SymphonyFramework > Build Validation` |
| エディタ | Asset Protection | 現在の保護モード | `Project Settings > SymphonyFramework` |
| エディタ | Asset Store Tools Packager | パス・パイプライン数・ウィンドウ起動 | `Project Settings > SymphonyFramework > Asset Store Tools Packager` |
| エディタ | Log | ログファイルの場所と `開く` | なし |

各パネル右上の `ドキュメント` を押すと対応するモジュール文書がブラウザで開きます。パネルの表示・非表示は `Project Settings > SymphonyFramework` の `Administrator` 節から個人設定として切り替えられます。

![Symphony Administrator ランタイムタブ（Play Mode 中）](./Images/editor/admin-runtime-tab.png)

![Symphony Administrator エディタタブ](./Images/editor/admin-editor-tab.png)

---

## ドキュメント表示

パッケージ同梱 HTML をオフラインで開きます（`Window > SymphonyFramework > Documentation`、各パネル右上の `ドキュメント`、コードからは `SymphonyFramework.Editor.Documentation.Open(DocumentPageEnum)`）。

HTML が見つからない場合は GitHub 上の正本 Markdown へフォールバックし、Console に警告を出します。正本は Markdown であり、HTML は `python scripts/build_module_docs.py` で生成してください。

---

## Framework設定

**入口**: `Project Settings > SymphonyFramework`

- **Features**: 有効な Runtime モジュール一覧とセットアップ起動ボタン
- **Asset Protection Mode**: `Enabled` / `Warning` / `Disabled`（`UserSettings/` 保存）
- **Partitura Logs**: 登録・取得・破棄のログ出力（`UserSettings/` 保存）
- **Debug HUD Shortcut**: Input Action 編集（既定 `Shift + D + P`、`DebugHUDConfig.asset` 保存）

---

## アセット保護

`AssetProtector`（`AssetPostprocessor`）が Framework 配下のアセット移動を検知し、GUID 参照破壊を防ぎます。意図して動かす場合は `Project Settings > SymphonyFramework` の `Asset Protection Mode` を `Warning` または `Disabled` にしてください。

---

## Addressablesへの自動登録

**入口**: `Project Settings > SymphonyFramework > Addressable Registration`（既定無効）

指定フォルダのアセットを専用グループ `SymphonyFramework` へ自動登録します。Addressables 2.0 以降の初期化が前提です。`Editor` / `Resources` フォルダ内・スクリプト・asmdef は登録しません。

---

## コマンドラインからの実行

CI やスクリプトから画面なしでツールを実行します（入口: `SymphonyFramework.Editor.CommandLine`、成功終了コード `0` / 失敗 `1`）。

```bash
Unity -batchmode -projectPath . -quit -logFile - \
  -executeMethod SymphonyFramework.Editor.CommandLine.GenerateEnums \
  -symphonyEnums scene,tags
```

:::details コマンドライン実行メソッド一覧（全 9 件）
| メソッド | すること | 主な引数 |
| --- | --- | --- |
| `ExportPackages` | `.unitypackage` 出力 | `-symphonyPipeline`, `-symphonyDirectories` |
| `ImportPackages` | 差分取り込み（**`-quit` を付けない**） | `-symphonyImportPath`（必須）, `-symphonyDirectories`, `-symphonyTimeout` |
| `GenerateEnums` | enum 生成 | `-symphonyEnums scene,tags,layers,audio` |
| `GeneratePauseCategories` | ポーズカテゴリー interface 生成 | なし |
| `GenerateFolders` | `FolderStructure.md` の不足フォルダ作成 | なし |
| `InstallPackages` | 推奨パッケージを無確認で導入 | なし |
| `ValidateBuild` | UXML/USS・フォント検証 | `-symphonyValidations uxml,fonts` |
| `SyncAddressables` | Addressables 登録同期 | なし |
| `MigrateLegacyNames` | 6.x 旧名書き換え | `-symphonyCheckOnly` |
:::

> [!NOTE]
> `ImportPackages` は取り込み完了後に自分で Editor を閉じるため **`-quit` を付けないでください。**

---

## 設定アセットの自動生成

`ConfigManager`（`EditorOrchestrator` 経由）が `FeatureConfig` / `SceneLoadConfig` / `AudioConfig` / `SaveDataConfig` / `DebugHUDConfig` の存在を保証します。

- Runtime 用 Config は `internal` 型で、Preloaded Assets へ自動登録されるため `Resources` も Addressables も不要です。
- 7.5 以前の `Assets/Resources/SymphonyFramework/` 配置もそのまま動作します。
- 6.15 以前の `SymphonyFrameWork` フォルダ名は GUID を保ったまま自動移行されます。

---

## Editorの初期化

`EditorOrchestrator` が Unity Editor のライフサイクルを統合管理し、アセット変更時の `AssetDatabase.Refresh` を最終段階に 1 回だけ集約実行します。詳細は [Architecture.md](./Architecture.md) を参照してください。

---

## 関連ドキュメント

- [トップページ](./index.md)
- [Modules/](./Modules/Partitura.md)
- [Architecture.md](./Architecture.md)
- [Deprecations.md](./Deprecations.md)
- [CHANGELOG.md](../CHANGELOG.md)
