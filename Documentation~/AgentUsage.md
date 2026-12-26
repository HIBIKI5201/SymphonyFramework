# AIエージェント向けAPI索引

この文書は、Symphony Frameworkを導入したプロジェクトの`Assets/`配下へ利用コードを書くAIエージェントが、**目的のnamespaceと入口の型から読むべきモジュール文書を引く**ための索引です。

APIの説明、コード例、実装時に誤りやすい判断は各モジュール文書を正本とします。必要なモジュール文書だけを読んでください。

- 常時守るルールは[AGENTS.md](../AGENTS.md)の`## 1. 常に守ること`にあります。この文書には複製しません。
- パッケージ本体を開発する場合は、[SymphonyWorkspaceのCONTRIBUTING.md](https://github.com/HIBIKI5201/SymphonyWorkspace/blob/dev/Documentation/CONTRIBUTING.md)に従います。

## APIの参照先

### Runtime主要モジュール

| 機能 | namespace | 主な入口 | モジュール文書 |
| --- | --- | --- | --- |
| Partitura | `SymphonyFramework.PartituraModule` | `Partitura`、`Component`、`PartituraReference<T>`、`IInjectable` | [Partitura](./Modules/Partitura.md) |
| Attacca | `SymphonyFramework.AttaccaModule` | `Attacca`、`Movimento`、`Stretto`、`StrettoInfo`、`LoadInfo`、`IInitializeAsync` | [Attacca](./Modules/Attacca.md) |
| Suite | `SymphonyFramework.SuiteModule` | `SuiteAsset`、`SuiteInfo`（操作は`Attacca`） | [Suite](./Modules/Suite.md) |
| Manuscript | `SymphonyFramework.ManuscriptModule` | `Manuscript`、`Content`、`LoadResult<T>`、`LoaderStrategy`、`PlayerPrefsLoaderStrategy`、`FileLoaderStrategy` | [Manuscript](./Modules/Manuscript.md) |
| Sonority | `SymphonyFramework.SonorityModule` | `Sonority`、`SoundRequest`、`SoundHandle`、`IAudioOutputPort` | [Sonority](./Modules/Sonority.md) |
| Fermata | `SymphonyFramework.FermataModule` | `Fermata`、`IPausable`、`Info` | [Fermata](./Modules/Fermata.md) |

### 補助・横断・Inspector属性

| 機能 | namespace | 主な公開型 | 参照先 |
| --- | --- | --- | --- |
| Debug（HUD・ログ・計測） | `SymphonyFramework.Debugger` | `HUD`、`Logger`、`StopWatch`、`LogKindEnum` | [Debug](./Modules/Debug.md) |
| Utility（非同期・Tween・補助） | `SymphonyFramework.Utility` | `SymphonyTask`、`Awaitable`、`Tween`、`StringUtil`、`ComponentUtil`、`VisualElement` | [Utility](./Modules/Utility.md) |
| Inspector属性 | `SymphonyFramework.Attribute` | `[ReadOnly]`、`[DisplayText]`、`[TagSelector]`、`[SceneNameSelector]`、`[SubclassSelector]` | [Inspector属性](./Modules/InspectorAttributes.md) |
| 共通インターフェース | `SymphonyFramework` | `IGameObject` | [パッケージ構成](./Architecture.md) |
| 共通例外 | `SymphonyFramework.Exceptions` | `NotInitializedException` | 各モジュール文書の「うまくいかないとき」 |
| Core定数 | `SymphonyFramework.Core` | `Constant`、`EditorConstant`（`#if UNITY_EDITOR`） | [パッケージ構成](./Architecture.md) |

### Editor専用モジュール（Playerビルド不可）

| 機能 | namespace | 主な入口・型 | 参照先 |
| --- | --- | --- | --- |
| MCP診断ツール | `SymphonyFramework.Editor.Debugger` | `McpTools` | [Debug](./Modules/Debug.md)・[利用コードの検証手順](./AgentVerification.md) |
| Administrator・文書・設定 | `SymphonyFramework.Editor` | `Administrator`、`Documentation`、`DocumentPageEnum`、`EditorConfigProvider`、`AssetProtector` | [Editor機能](./EditorTools.md) |
| 自動enum生成 | `SymphonyFramework.Editor` | `AutoEnumGenerator`、`EnumGenerator`、`AutoEnumGeneratorConfig` | [AutoEnumGenerator](./Modules/AutoEnumGenerator.md) |
| Asset Store Tools Packager | `SymphonyFramework.Editor` | `AssetStoreToolsPackager`、`AssetStoreToolsPackagePipeline`、`AssetStoreToolsPackageStepStrategy` | [Asset Store Tools Packager](./Modules/AssetStoreToolsPackager.md) |
| コマンドラインからのツール実行 | `SymphonyFramework.Editor` | `CommandLine` | [Editor機能](./EditorTools.md#コマンドラインからの実行) |
| 構成生成・パッケージ導入 | `SymphonyFramework.Editor` | `FolderGenerator`、`AssemblyGenerator`、`PackageLoader` | [Project Structure Tools](./Modules/ProjectStructureTools.md) |
| ビルド検証 | `SymphonyFramework.Editor` | `Project Settings > SymphonyFramework > Build Validation`、`CommandLine.ValidateBuild` | [Build Validation](./Modules/BuildValidation.md) |

## UnityEngineとの同名型に関する注意

`Awaitable`（`SymphonyFramework.Utility`）、`VisualElement`（`SymphonyFramework.Utility`）、`Logger`（`SymphonyFramework.Debugger`）、`Component`（`SymphonyFramework.PartituraModule`）は、`UnityEngine` / `UnityEngine.UIElements` と同名です。両方の名前空間を `using` するファイルでは `using` エイリアスまたは `global::` 完全修飾で曖昧（CS0104）を防いでください。

## 非推奨APIと移行

非推奨APIの移行先と削除予定は[Deprecations.md](./Deprecations.md)を正本とします。6.x（`SymphonyFrameWork.*`）からの移行手順は[Migration7.md](./Migration7.md)、時系列の変更経緯は[CHANGELOG.md](../CHANGELOG.md)を参照してください。古いコードを修正するときは、現在のバージョンのソースとこれらを確認し、過去バージョンのnamespaceやAPI一覧をこの文書へ固定しないでください。
