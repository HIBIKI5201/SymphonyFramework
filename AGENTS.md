# AGENTS.md — Symphony Framework 利用ガイド

このファイルは、Symphony Frameworkを導入したプロジェクトで作業するAIエージェント向けの**ドキュメント導線と常時ルール**です。API説明やコード例を重複させず、必要な文書の該当箇所だけを読めるようにしています。

パッケージは通常`Packages/symphonyframework/`、ソース導入時は`Assets/SymphonyFramework/`にあります。以下の相対リンクはどちらの配置でもパッケージルートから解決してください。

## 0. 作業内容ごとの参照先

| やること | 読むもの |
| --- | --- |
| 機能、インストール、初期設定を知る | [Documentation~/index.md](./Documentation~/index.md)の「Symphony Frameworkでできること」「インストール」「初期設定」 |
| namespaceや入口の型から、読むべきモジュール文書を引く | [AgentUsage.md](./Documentation~/AgentUsage.md) |
| Partituraを使う | [Partitura.md](./Documentation~/Modules/Partitura.md) |
| Attaccaを使う | [Attacca.md](./Documentation~/Modules/Attacca.md) |
| Suiteを使う | [Suite.md](./Documentation~/Modules/Suite.md) |
| Manuscriptを使う | [Manuscript.md](./Documentation~/Modules/Manuscript.md) |
| Sonorityを使う | [Sonority.md](./Documentation~/Modules/Sonority.md) |
| Fermataを使う | [Fermata.md](./Documentation~/Modules/Fermata.md) |
| HUD、ログ、処理時間計測を使う | [Debug.md](./Documentation~/Modules/Debug.md) |
| Awaitable、Tween、文字列、Componentの補助を使う | [Utility.md](./Documentation~/Modules/Utility.md) |
| Inspector属性を使う | [InspectorAttributes.md](./Documentation~/Modules/InspectorAttributes.md) |
| アセンブリ、フォルダ、初期化順、公開の入口と拡張点を調べる | [Architecture.md](./Documentation~/Architecture.md) |
| AutoEnumGeneratorを使う | [AutoEnumGenerator.md](./Documentation~/Modules/AutoEnumGenerator.md) |
| Asset Store Tools Packagerを使う | [AssetStoreToolsPackager.md](./Documentation~/Modules/AssetStoreToolsPackager.md) |
| FolderGenerator、AssemblyGenerator、SymphonyPackageLoaderを使う | [ProjectStructureTools.md](./Documentation~/Modules/ProjectStructureTools.md) |
| Symphony Administrator、アセット保護、Editorの初期化を調べる | [EditorTools.md](./Documentation~/EditorTools.md) |
| 利用コードをコンパイル・Play Mode・ビルドで確認する | [AgentVerification.md](./Documentation~/AgentVerification.md) |
| 6.x（`SymphonyFrameWork.*`）から 7.0.0 へ上げる | [Migration7.md](./Documentation~/Migration7.md) |
| 非推奨APIと移行方法、削除予定を調べる | [Deprecations.md](./Documentation~/Deprecations.md) |
| バージョン差分の経緯を調べる | [CHANGELOG.md](./CHANGELOG.md) |
| フレームワーク本体を開発・変更する | [SymphonyWorkspaceのCONTRIBUTING.md](https://github.com/HIBIKI5201/SymphonyWorkspace/blob/dev/Documentation/CONTRIBUTING.md) |

**モジュール文書は1ファイルで完結します。** 機能一覧、クイックスタート、うまくいかないとき、守ること、対応するEditor機能がそろっているため、1つのモジュールを使うために複数の文書を読む必要はありません。

人が読む場合は、Unityから`Window > SymphonyFramework > Documentation`でブラウザ版（`Documentation~/Html/`）を開けます。**AIエージェントはMarkdownの正本を読んでください。** HTMLは同じ内容の生成物です。

## 1. 常に守ること

1. `Packages/manifest.json`またはパッケージの`package.json`で、実際の導入バージョンを確認する。
2. 利用側コードだけを`Assets/`へ書き、`Packages/symphonyframework/`や`Assets/SymphonyFramework/`のパッケージ本体を直接編集しない。
3. 利用側asmdefから`SymphonyFramework`を参照する。自動生成enumを使う場合だけ`SymphonyFramework.Enum`も参照する。
4. `SceneLoadConfig`、`AudioConfig`、`SaveDataConfig`は`internal`である。InspectorまたはProject Settingsから設定し、型として参照しない。
5. 主要APIはstatic Facadeである。`new`や`.Instance`を使わない。
6. 初期化は`SymphonyOrchestrator`が自動実行する。Bootstrap用GameObjectや専用シーンを作らない。
7. Runtimeコードから`SymphonyFramework.Editor`を参照しない。
8. 登録APIと解除APIを同じライフサイクルの対として実装する。
9. `Library/SymphonyFramework/Cache/Log.txt`はEditor用の生成キャッシュである。編集もコミットもせず、不要なら削除してよい。

## 2. 文書の読み方

- モジュール文書を、API利用例、失敗時の動き、守ること、対応するEditor機能の正本とする。コード例をAGENTS.mdや他の案内文書へ複製しない。
- 実装前は[Documentation~/Modules/](./Documentation~/Modules/)から対象モジュールの文書だけを読む。
- 検証時だけ[AgentVerification.md](./Documentation~/AgentVerification.md)を読む。
- 文書と導入済みコードが食い違う場合は、現在のバージョンの公開シグネチャ、XMLドキュメント、CHANGELOGを確認する。推測で古いAPIへ合わせない。

## 3. 禁止事項

- パッケージ本体や自動生成enum・設定アセットを手で編集する。
- `internal` APIへリフレクション等で依存する。
- Editor専用APIをRuntime asmdefへ入れる。
- 検証用コード、シーン、セーブデータを利用プロジェクトへ残す。
