# Editor機能

Symphony Frameworkが提供するEditor拡張の索引です。モジュールごとの詳細は[Modules/](./Modules/)を参照してください。

Runtime APIの使い方は[Modules/](./Modules/)の各モジュール文書にあります。アセンブリ構成と初期化順は[Architecture.md](./Architecture.md)を参照してください。

ほとんどのEditor機能はGUI操作を入口とします。CIなどから画面なしで実行する方法は[コマンドラインからの実行](#コマンドラインからの実行)にあります。

## 一覧

メニューの基準パスは `Tools/SymphonyFramework/`、ウィンドウは `Window/SymphonyFramework/`、Project Settingsは `SymphonyFramework` です。

| 機能 | 入口 |
| --- | --- |
| [メインツールバー拡張](#メインツールバー拡張) | Main Toolbar の音符アイコン付き`Symphony Framework`プルダウン |
| [セットアップ](#セットアップ) | `Window > SymphonyFramework > Setup`。新規導入時は自動で開く |
| [Symphony Administrator](#symphony-administrator) | `Window > SymphonyFramework > Symphony Administrator` |
| [ドキュメント表示](#ドキュメント表示) | `Window > SymphonyFramework > Documentation`、各Project Settings画面の `ドキュメント` |
| [Framework設定](#framework設定) | `Project Settings > SymphonyFramework` |
| [Manuscript設定](./Modules/Manuscript.md#editor機能) | `Project Settings > SymphonyFramework > Manuscript` |
| [Asset Store Tools Packager設定](./Modules/AssetStoreToolsPackager.md#asset-store-tools-packager設定) | `Project Settings > SymphonyFramework > Asset Store Tools Packager` |
| [Asset Store Tools Packager](./Modules/AssetStoreToolsPackager.md#asset-store-tools-packager) | `Tools > SymphonyFramework > ExportAssetStoreToolsFolder`。出力完了ログのリンクから出力先を開ける |
| [出力手順のパイプライン](./Modules/AssetStoreToolsPackager.md#出力手順のパイプライン) | `Assets > Create > SymphonyFramework > Asset Store Tools Package Pipeline` |
| [AutoEnumGenerator](./Modules/AutoEnumGenerator.md) | 自動実行。手動生成はSymphony Administratorから |
| [FolderGenerator](./Modules/ProjectStructureTools.md#foldergenerator) | `Tools > SymphonyFramework > FolderGenerator` |
| [AssemblyGenerator](./Modules/ProjectStructureTools.md#assemblygenerator) | メニューなし。他のEditor機能から呼ばれる |
| [PackageLoader](./Modules/ProjectStructureTools.md#packageloader) | `Tools > SymphonyFramework > PackageLoader` |
| [HUD](./Modules/Debug.md#editor機能) | `Shift + D + P`、`Tools > SymphonyFramework > HUD > Show` / `Hide` |
| [ログのファイル出力](./Modules/Debug.md#editor機能) | 自動実行 |
| [McpTools](./Modules/Debug.md#機能一覧) | メニューなし。外部ツールから呼ぶ |
| [アセット保護](#アセット保護) | 自動実行。強さは`Project Settings > SymphonyFramework` |
| [ポーズカテゴリーの生成](./Modules/Fermata.md#ポーズカテゴリーの生成) | `Project Settings > SymphonyFramework > Fermata`。設定した名前から `IPausable` を継承した空のinterfaceを生成する |
| [Build Validation](./Modules/BuildValidation.md) | `Project Settings > SymphonyFramework > Build Validation`、`Tools > SymphonyFramework > Build Validation > Validate UXML Dependencies` / `Validate Fonts` |
| [Suiteの依存検証](./Modules/Suite.md#editor機能) | `SuiteAsset` のInspector。依存グラフの検証結果と実行層を表示する |
| [Inspector属性](./Modules/InspectorAttributes.md#editor機能) | 利用側のフィールドへ属性を付ける |
| [6.x 旧名の書き換え](./Migration7.md#旧名の書き換えツール) | `Tools > SymphonyFramework > Migrate 6.x Names`。6.x の型名・`using` を一括更新する |
| [Addressablesへの自動登録](#addressablesへの自動登録) | `Project Settings > SymphonyFramework > Addressable Registration`。有効にすると自動実行 |
| [コマンドラインからの実行](#コマンドラインからの実行) | Unityの起動引数 `-executeMethod SymphonyFramework.Editor.CommandLine.<メソッド名>` |
| [設定アセットの自動生成](#設定アセットの自動生成) | 自動実行 |
| [Editorの初期化](#editorの初期化) | 自動実行 |

### 設定ファイルの置き場

| ファイル | 内容 | 版管理 |
| --- | --- | --- |
| `ProjectSettings/Packages/symphonyframework/AutoEnumGeneratorConfig.asset` | enum自動生成の有効・無効 | 含める（プロジェクト共有） |
| `ProjectSettings/Packages/symphonyframework/BuildValidationConfig.asset` | ビルド前検証の有効・無効、UXMLの起点、フォントの検証条件 | 含める（プロジェクト共有） |
| `ProjectSettings/Packages/symphonyframework/AssetStoreToolsPackagerData.asset` | Packagerの入出力パス | 含める（プロジェクト共有） |
| `Assets/Settings/SymphonyFramework/FeatureConfig.asset` | 初期化するRuntimeモジュールの選択と、セットアップ完了の印 | 含める（プロジェクト共有） |
| `UserSettings/SymphonyFramework/UserSettingConfig.asset` | アセット保護の強さ、Partituraのログ設定、ManuscriptのPlay Mode持ち越し | **含めない（開発者ごと）** |
| `Assets/Settings/SymphonyFramework/*.asset` | `SceneLoadConfig` / `AudioConfig` / `SaveDataConfig` / `DebugHUDConfig` | 含める |
| `ProjectSettings/Packages/symphonyframework/AddressableRegistrationConfig.asset` | Addressablesへ自動登録するフォルダとラベル | 含める（プロジェクト共有） |
| `<Asset Store Tools Path>/PackagerConfig.json` | Packagerの除外フォルダと強制包含拡張子 | 含める |
| `<Asset Store Tools Path>/PackageVersions.json` | ディレクトリごとの現在リビジョン | 含める |
| `<Asset Store Tools Path>/<ディレクトリ>/ExportedVersion.json` | そのパッケージを出力した時点のリビジョン | 含める |
| `Library/SymphonyFramework/Cache/Log.txt` | `Logger`の出力 | **含めない（生成物）** |

---

## メインツールバー拡張

Unity 6000.3以降の公式Main Toolbar APIを使用し、日常的なEditor操作を音符アイコン付き`Symphony Framework`プルダウンへまとめます。外部のToolbar拡張パッケージやUnity内部型への反射には依存しません。

| 項目 | 内容 |
| --- | --- |
| `Scene Init` | 次回のPlay Mode開始時に初期シーン処理を実行するか切り替える |

`Scene Init`は選択のたびにチェック状態を反転します。`SceneLoadConfig.asset`の設定を変更するため、プロジェクト共有の差分になります。プルダウンを非表示にした場合は、メインツールバーのコンテキストメニューにある`Symphony Framework`グループから再表示できます。

---

## セットアップ

使う機能を選ぶウィンドウです。新しく導入したプロジェクトは全ての機能が無効の状態で始まり、このウィンドウでONにした機能だけが動きます。

**入口**: `Window > SymphonyFramework > Setup`、`Project Settings > SymphonyFramework` の `セットアップを開く`。**新規導入時はEditorの初期化後に自動で開きます。**

**項目**:

| 区分 | 機能 | OFFのとき |
| --- | --- | --- |
| Runtime モジュール | Manuscript / Fermata / Partitura / Attacca / Suite / Sonority / Debug HUD | Play開始時に初期化しない。公開APIは `NotInitializedException`（Try形式は失敗を返す）。Attaccaが無効なら初期シーン処理も行わない |
| Editor 機能 | Auto Enum Generator | 自動生成enumの初回生成と自動更新を行わない |
| Editor 機能 | Build Validation | ビルド前の検証を行わない |

**操作**:

- `すべてON` / `すべてOFF` で一括で切り替えられます。
- `適用して閉じる` を押すまで保存しません。押さずに閉じた場合、次にEditorを起動したときにもう一度開きます。
- **Suite は Attacca を必要とします。** Suite をONにすると Attacca もONになり、Attacca をOFFにすると Suite もOFFになります。
- 各行の `ドキュメント` で、その機能の文書が開きます。

**注意点**:

- **7.0.0以前から使っているプロジェクトを更新した場合は、全ての機能を有効にした `FeatureConfig.asset` を作り、ウィンドウは開きません。** 既存の設定アセット（`SceneLoadConfig` など）が1つでもあれば既存プロジェクトとみなします。
- `FeatureConfig.asset` が見つからないビルドでは、全ての機能を有効として扱います。
- **`Tween.PausableTweening` は Fermata のポーズ状態を読みます。** Fermata をOFFにした状態で呼ぶと `NotInitializedException` になります。ポーズに追従しない `Tween.Tweening` は Fermata が無くても使えます。
- Editor 機能のON／OFFは、それぞれの既存の設定（`AutoEnumGeneratorConfig`、`BuildValidationConfig`）へ保存します。細かな設定は Project Settings の各画面で行ってください。Auto Enum Generator をONにするとシーン一覧の自動更新が有効になり、OFFにするとシーン一覧・タグ・レイヤーの自動更新がすべて無効になります。
- バッチモード（CI）ではウィンドウを開きません。

---

## Symphony Administrator

Frameworkの各サブシステムの状態を1つのウィンドウで確認する管理パネルです。UI Toolkitで構成されています。

**入口**: `Window > SymphonyFramework > Symphony Administrator`

**カテゴリー**: ウィンドウ上部のタブで「ランタイム」と「エディタ」を切り替えます。選んだカテゴリーのパネルだけが並びます。

| カテゴリー | パネル | 内容 | `設定を開く` の移動先 |
| --- | --- | --- | --- |
| ランタイム | Fermata | ポーズ状態の確認と切り替え | `Project Settings > SymphonyFramework > Fermata` |
| ランタイム | Partitura | 登録済みインスタンスの一覧と登録状態 | `Project Settings > SymphonyFramework`（ログ設定） |
| ランタイム | Attacca | ロード済みシーンと進行中のロード | `SceneLoadConfig` アセット |
| ランタイム | Suite | 追跡中のSuiteの状態、進捗、保持しているシーン | `SceneLoadConfig` アセット |
| ランタイム | Manuscript | 全対応型の一覧、Registry／Window専用インスタンスの接続状態、非接続編集とPlay Modeへの持ち越し | `Project Settings > SymphonyFramework > Manuscript` |
| ランタイム | Sonority | 登録済みのオーディオグループと現在の音量（dB） | `AudioConfig` アセット |
| ランタイム | Debug HUD | 初期化・利用可否・表示状態・追加テキスト登録数の確認とShow / Hide | `Project Settings > SymphonyFramework`（Shortcut） |
| エディタ | Features | セットアップで選んだモジュールとEditor機能の有効状態、`セットアップを開く` | `Project Settings > SymphonyFramework` |
| エディタ | Auto Enum Generator | enumの手動生成ボタンと自動生成の有効・無効 | なし（パネル内で設定） |
| エディタ | Build Validation | ビルド時の検証の有効状態と、UXML・フォントの手動検証 | `Project Settings > SymphonyFramework > Build Validation` |
| エディタ | Asset Protection | 現在の保護モード | `Project Settings > SymphonyFramework` |
| エディタ | Asset Store Tools Packager | 設定済みのパスとパイプライン数、ウィンドウを開くボタン | `Project Settings > SymphonyFramework > Asset Store Tools Packager` |
| エディタ | Log | ログファイルの出力状態と場所、`開く` / `フォルダを表示` | なし |

各パネルの詳細は、対応する[モジュール文書](./Modules/)にあります。**各パネルの右上にある `ドキュメント` を押すと、そのモジュールの文書がブラウザで開きます。** 隣の `設定を開く` は、そのパネルの設定を編集する画面へ移ります。

**表示の切り替え**: `Project Settings > SymphonyFramework` の `Administrator` 節で、パネルごとに表示・非表示を選べます。カテゴリーごとの `すべて表示` / `すべて隠す` もあります。開発者ごとの設定で、`UserSettings/` に保存します。Administrator を開いたままでも切り替えは反映されます。

**注意点**:

- **セットアップで無効にしたモジュールのパネルは、表示設定にかかわらず「無効（Setup で有効化）」の1行だけになります。**
- 環境設定に当たる値（Input Action、保護モード、Packager のパスなど）は Administrator では編集しません。`設定を開く` から各設定画面で編集してください。
- 既存の7つのパネルは `SymphonyFramework.Editor` 名前空間の登録済みUXMLカスタム要素として構築されます。7.2.0 で追加したパネルはコードで構築します。
- Runtimeの状態を表示するパネルは、Play Mode中にRegistryへ接続します。ManuscriptはEdit ModeでもWindow専用インスタンスを編集・保存できます。
- 既存のパネルはViewModelの変更通知で更新されます。7.2.0 で追加したパネルとセットアップの有効状態は、ウィンドウを開いている間0.5秒ごとに確認します。

---

## ドキュメント表示

パッケージへ同梱したドキュメントをブラウザで開きます。オフラインで読めます。

**入口**:

| 操作 | 開く文書 |
| --- | --- |
| `Window > SymphonyFramework > Documentation` | 索引（`Documentation~/Html/index.html`） |
| Symphony Administrator の各パネル右上の `ドキュメント` | そのパネルに対応するモジュール文書 |
| `Project Settings > SymphonyFramework` の `ドキュメント` | この文書（Editor機能） |
| `Project Settings > SymphonyFramework > Manuscript` の `ドキュメント` | [Manuscript](./Modules/Manuscript.md) |
| `Project Settings > SymphonyFramework > Asset Store Tools Packager` の `ドキュメント` | [Asset Store Tools Packager](./Modules/AssetStoreToolsPackager.md) |
| `Project Settings > SymphonyFramework > Build Validation` の `ドキュメント` | [Build Validation](./Modules/BuildValidation.md) |
| `Project Settings > SymphonyFramework > Fermata` の `ドキュメント` | [Fermata](./Modules/Fermata.md) |

**コードから開く**: `SymphonyFramework.Editor.Documentation.Open(DocumentPageEnum)`。Editor専用の公開APIです。

```csharp
Documentation.Open(DocumentPageEnum.Attacca);
```

**注意点**:

- **同梱HTMLが見つからない場合は、GitHub上の正本Markdownを開き、Consoleへ警告を出します。** 開けないことで作業を止めないためで、`Open` は例外を投げません。
- **フォールバック先は `main` ブランチです。** リポジトリにバージョンタグが無いため、導入バージョンで固定できません。
- HTMLは生成物です。内容の修正は `Documentation~/` のMarkdownへ行い、開発用リポジトリの `scripts/build_module_docs.py` で再生成してください。

---

## Framework設定

Framework全体の個人設定とプロジェクト共有設定です。

**入口**: `Project Settings > SymphonyFramework`

**項目**:

| 項目 | 内容 |
| --- | --- |
| Features | 有効なRuntimeモジュールの一覧と、セットアップを開くボタン |
| Asset Protection Mode | Framework配下のアセット移動に対する保護の強さ。`Enabled` / `Warning` / `Disabled` |
| Partitura Logs | 登録、取得、破棄のEditorログを開発者ごとに切り替える |
| Debug HUD Shortcut | EditorとDevelopment BuildでHUD表示を切り替えるInput Action。既定は`Shift + D + P` |

**保存先**:

| 設定 | ファイル |
| --- | --- |
| Asset Protection / Partitura Logs | `UserSettings/SymphonyFramework/UserSettingConfig.asset` |
| Debug HUD Shortcut | `Assets/Settings/SymphonyFramework/DebugHUDConfig.asset` |

**注意点**:

- `UserSettings/` は開発者ごとの設定です。**版管理へ含めないでください。** 他の開発者の保護モードやログ設定を上書きします。
- `DebugHUDConfig.asset` はプラットフォームごとのBindingをチームで共有する設定です。版管理へ含めてください。

---

## アセット保護

`AssetProtector`（`AssetPostprocessor`）が、Framework配下のアセット移動を検知して差し戻します。誤ってFramework本体を動かし、利用側プロジェクトのGUID参照を壊すことを防ぎます。

**入口**: 自動実行。強さは `Project Settings > SymphonyFramework` の `Asset Protection Mode`

| モード | 挙動 |
| --- | --- |
| `Enabled`（既定） | 移動を常に差し戻す。1回だけダイアログで通知する |
| `Warning` | ダイアログで、続行するか差し戻すかを選ばせる |
| `Disabled` | 移動を通し、Consoleへ通常ログを出す |

**注意点**:

- 意図してFramework配下のファイルを動かす場合は、`Asset Protection Mode` を `Warning` または `Disabled` にしてから操作してください。
- 保護の対象はFrameworkルート（`Packages/symphonyframework` または `Assets/SymphonyFramework`）とその配下です。

---

## Addressablesへの自動登録

指定したフォルダのアセットを、Addressablesの専用グループ `SymphonyFramework` へ自動で登録します。既定では無効です。

**入口**: `Project Settings > SymphonyFramework > Addressable Registration`

| 項目 | 内容 |
| --- | --- |
| Auto Register | 自動登録を有効にする |
| Folders > Folder | 対象フォルダ。配下のすべてが対象になり、入れ子のフォルダでは深い方の設定を使う |
| Folders > Label | 登録するアセットへ付けるラベル。空なら `SymphonyFramework` |

アドレスはアセットのパス（`Assets/Data/Enemy.asset` など）です。アセットの追加、移動、削除の直後に登録を合わせ、既に期待どおりなら何も書き換えません。

**注意点**:

- Addressables 2.0以降が導入済みで、`Window > Asset Management > Addressables > Groups` で初期化されていることが前提です。Frameworkが勝手に初期化することはありません。
- **ほかのグループへ登録済みのアセットも、対象フォルダにあれば専用グループへ移り、アドレスが変わります。** 専用グループの内容は設定から決まるため、手での編集は次の登録で戻ります。
- `Editor` と `Resources` フォルダの中、スクリプト、asmdefは登録しません。
- 登録漏れは、Addressables Analyzeの `Symphony Framework Registration` で確認と修正ができます。
- 自動登録を無効に戻しても、登録済みの内容は残ります。

---

## コマンドラインからの実行

ツールを、CIやスクリプトから画面の操作なしで実行します。入口は `SymphonyFramework.Editor.CommandLine` の静的メソッドです。

```bash
Unity -batchmode -projectPath . -quit -logFile - \
  -executeMethod SymphonyFramework.Editor.CommandLine.GenerateEnums \
  -symphonyEnums scene,tags
```

| メソッド | すること | 引数（すべて省略可。例外は表に記載） |
| --- | --- | --- |
| `ExportPackages` | Asset Store Tools のディレクトリを `.unitypackage` に出力する | `-symphonyPipeline <名前かアセットパス>`（省略時は設定の先頭）、`-symphonyDirectories A,B`（省略時は除外設定以外のすべて） |
| `ImportPackages` | 出力済みフォルダから新規と更新のパッケージを取り込む。**`-quit` を付けない** | `-symphonyImportPath <フォルダ>`（**必須**）、`-symphonyDirectories A,B`、`-symphonyTimeout <秒>`（省略時は600） |
| `GenerateEnums` | enumを生成する。自動更新の設定にはよらない | `-symphonyEnums scene,tags,layers,audio` |
| `GeneratePauseCategories` | ポーズカテゴリーのinterfaceを生成する | なし |
| `GenerateFolders` | `FolderStructure.md` のうち、無いフォルダを作る | なし |
| `InstallPackages` | 推奨パッケージの不足分を**確認なしで**導入する | なし |
| `ValidateBuild` | UXML/USSの依存とフォント設定を検証する | `-symphonyValidations uxml,fonts` |
| `SyncAddressables` | 設定したフォルダの登録をAddressablesへ合わせる。自動登録が無効でも実行する | なし |
| `MigrateLegacyNames` | 6.x の名前を書き換える | `-symphonyCheckOnly`（書き換えず、残っていれば失敗させる） |

**終了コード**: 成功なら0、失敗なら1です。失敗の内容はログの例外に出ます。知らない `-symphony` 引数と、存在しない名前の指定も失敗にします。

**注意点**:

- `ImportPackages` 以外は `-quit` を付けて実行します。`ImportPackages` は、取り込みとコンパイルが終わってから自分でEditorを閉じます。Unityの取り込みはメソッドから戻った後に進むため、`-quit` を付けると何も取り込まれません（付いていれば失敗させます）。
- スクリプトにコンパイルエラーがあると、Unityは `-executeMethod` を実行する前に終了します。`MigrateLegacyNames` のようにエラーを直すためのツールは、Unityの引数 `-ignorecompilererrors` を併用してください。
- 名前で指定したディレクトリは、Packagerの除外設定より優先します。取り込みでは、ローカルの方が新しいパッケージも名前で指定すれば取り込みます。
- 開いているEditorのメニューやスクリプトから呼んだ場合、Editorは閉じません。

---

## 設定アセットの自動生成

`ConfigManager` が、Framework動作に必要な設定アセットの存在を保証します。

**入口**: 自動実行（`EditorOrchestrator` の初期化から呼ばれます）

**対象**:

| 種別 | アセット | 置き場 |
| --- | --- | --- |
| Runtime（`ScriptableObject`） | `FeatureConfig` / `SceneLoadConfig` / `AudioConfig` / `SaveDataConfig` / `DebugHUDConfig` | `Assets/Settings/SymphonyFramework/`（7.5以前から使うプロジェクトでは `Assets/Resources/SymphonyFramework/`） |
| Editor（`ScriptableSingleton`） | `AutoEnumGeneratorConfig` | `ProjectSettings/Packages/symphonyframework/` |
| Editor（`ScriptableSingleton`） | `UserSettingConfig` | `UserSettings/SymphonyFramework/` |

**注意点**:

- **Runtime用のConfigは `internal` です。** コードから型として参照できません。InspectorとProject Settingsから設定してください。
- **Runtime用のConfigはビルドへ自動で同梱されます。** Project Settings（Player）のPreloaded Assetsへ登録するため、`Resources` フォルダもAddressablesも要りません。登録はEditorの起動時とビルドの直前に確かめ、漏れていれば直します。
- **Runtime用のConfigは `Assets/` の中で自由に移動できます。** 場所はGUIDで覚えます。
- **7.5以前に作られた `Assets/Resources/SymphonyFramework/` の設定は、そのまま使えます。** 自動では動かしません。`Resources` の外へ移したい場合は、Projectウィンドウで移動してEditorを開き直すと、Preloaded Assetsからの同梱へ切り替わります。
- 生成された設定アセットを複製しないでください。登録されている1つだけを読みます。
- **6.15以前の表記（`SymphonyFrameWork`）で作られたフォルダは、存在確認より前に現在の表記（`SymphonyFramework`）へ移します。** 対象は `Assets/Resources/`、`Assets/Scripts/`、`Assets/Editor/`、`UserSettings/` の直下のフォルダと、自動生成した asmdef・ポーズカテゴリーのコードです。`AssetDatabase.MoveAsset` で移すため GUID は保たれます。旧表記と現在の表記が別のフォルダとして両方ある場合（大文字小文字を区別する環境）は、自動ではまとめずエラーを出して初期化を止めます。片方へ手でまとめてから開き直してください。
- **Project Settingsの画面を開いただけでは生成されません。** 設定画面は未生成である旨と生成ボタンを表示するだけで、生成そのものは `EditorOrchestrator` の入口を通ります。`AssetDatabase.Refresh` を1回へまとめる集約の外側でアセットが変わらないようにするためです。

---

## Editorの初期化

`EditorOrchestrator` が、Unity EditorのホストライフサイクルをFrameworkの初期化・終了フェーズへ変換します。各Editorモジュールはこれ経由で開始・終了します。

詳細は[Architecture.md の「起動と終了」](./Architecture.md)を参照してください。

**注意点**:

- `AssetPostprocessor` は任意のタイミングで呼ばれるため、各PostProcessorは変更の種類を記録してOrchestratorへ通知するだけにしています。ファイル生成と `AssetDatabase.Refresh` はOrchestratorがまとめて1回だけ実行します。
- Editor起動時に複数のモジュールがアセットを変更しても、`AssetDatabase.Refresh` は最終段階で必要な場合に1回だけ走ります。

---

## 関連ドキュメント

- [トップページ](./index.md) — 機能一覧、インストール、初期設定、各モジュールへの入口
- [Modules/](./Modules/) — モジュールごとのEditor機能と利用方法
- [Architecture.md](./Architecture.md) — アセンブリ構成、初期化順、公開型の関係
- [Deprecations.md](./Deprecations.md) — 非推奨APIと削除予定
- [CHANGELOG.md](../CHANGELOG.md) — 変更履歴
