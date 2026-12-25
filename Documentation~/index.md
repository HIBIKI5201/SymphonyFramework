# Symphony Framework

Symphony Frameworkは、Unityゲームで何度も作ることになる「シーン遷移」「サービス共有」「セーブ」「オーディオ」「ポーズ」を、同じ使い方で扱えるようにまとめたフレームワークです。

最初のシーンより前に自動で初期化されるため、専用のBootstrapシーンやManagerプレハブを用意せず、必要な機能から使い始められます。

- 対応Unity: **Unity 6（6000.0）以降**
- 現在のバージョン: **7.11.1**（6.x から上げる場合は [移行ガイド](./Migration7.md)）
- ライセンス: **MIT**

## Symphony Frameworkでできること

| やりたいこと | 使う機能 |
| --- | --- |
| シーンを跨いでサービスやComponentを共有したい | [Partitura](./Modules/Partitura.md) |
| シーンを非同期で読み込み、切り替えの順序、進捗、Active Sceneを管理したい | [Attacca](./Modules/Attacca.md) |
| 複数のシーンを依存順にまとめて読み込みたい | [Suite](./Modules/Suite.md) |
| データ型ごとに保存・読み込み・削除したい | [Manuscript](./Modules/Manuscript.md) |
| AudioMixerGroupごとの再生元と音量をまとめたい | [Sonority](./Modules/Sonority.md) |
| ゲーム全体を止め、待機やTweenもポーズへ追従させたい | [Fermata](./Modules/Fermata.md) |
| 実行中の状態、FPS、ログ、処理時間を確認したい | [Debug](./Modules/Debug.md) |
| Scene、Tag、Layer等をenum化し、Inspector入力を安全にしたい | [Editor機能](./EditorTools.md) |

すべてを導入時に設定する必要はありません。使いたい機能のモジュール文書とサンプルから始められます。

## まず試す

1. Package Managerからパッケージを導入します。
2. Unityのコンパイル完了を待ちます。必要な設定アセットとenumが自動生成されます。
3. Package Managerの`Samples`から、試したい機能のサンプルをインポートします。
4. サンプルシーンを開いてPlayします。

Attacca SampleとSuite Sampleは対象シーンをBuild Settingsへ追加、Sonority SampleはAudioMixerの設定が必要です。各サンプルの説明は[サンプル](#サンプル)にあります。

## インストール

### Unity Package Managerから導入する

Unityで`Window > Package Manager`を開き、`+ > Install package from git URL...`へ次のURLを入力します。

```text
https://github.com/HIBIKI5201/SymphonyFramework.git
```

`Packages/manifest.json`へ直接追加する場合:

```json
{
  "dependencies": {
    "symphonyframework": "https://github.com/HIBIKI5201/SymphonyFramework.git"
  }
}
```

#### バージョンを固定する

URLの末尾へ`#v<バージョン>`を付けると、そのバージョンに固定できます。Package Managerへ入力するURLでも、`Packages/manifest.json`でも同じです。

```json
{
  "dependencies": {
    "symphonyframework": "https://github.com/HIBIKI5201/SymphonyFramework.git#v7.10.1"
  }
}
```

- 指定できるバージョンは[タグの一覧](https://github.com/HIBIKI5201/SymphonyFramework/tags)で確認できます。
- `#`以降を省くと、`main`ブランチの内容が入ります。タグは`main`へのリリース前に`develop`へ入った時点で付くため、一覧の最新版が`main`より新しいことがあります。
- 更新するときは、`#`以降を新しいバージョンへ書き換えます。

### Assetsとして導入する

ソースを直接配置する場合は、フレームワークのルートを次のパスにします。

```text
Assets/SymphonyFramework
```

Editor拡張のパス判定とアセット保護がこの配置を前提とするため、フォルダ名は変更しないでください。

### 依存パッケージ

依存関係は`package.json`に定義され、UPM導入時にUnityが解決します。

| パッケージ | バージョン | 用途 |
| --- | --- | --- |
| Addressables | `2.9.1` | UI Toolkitアセットの非同期ロード |
| Input System | `1.18.0` | Debug HUDのShortcut |
| Newtonsoft Json | `3.2.2` | Save Data、診断、Asset Store ToolsのJSON処理 |
| Test Framework | `1.6.0` | パッケージ同梱テスト |
| Audio / IMGUI / JSON Serialize / UIElements modules | `1.0.0` | Frameworkが直接使用するUnity組み込みModule |

## 初期設定

**新しく導入したプロジェクトでは、全ての機能が無効の状態で始まります。** 導入後のコンパイルが終わると `Symphony Framework Setup` ウィンドウが開くので、使う機能をONにして `適用して閉じる` を押してください。選ばなかった機能は初期化されず、呼び出すと `NotInitializedException` になります。後から `Window > SymphonyFramework > Setup` でいつでも変更できます。

7.0.0以前から使っているプロジェクトを更新した場合は、全ての機能が有効のまま移行し、ウィンドウは開きません。

導入後のコンパイルで、次の設定アセットとコードが利用プロジェクト側へ生成されます。`Scripts/SymphonyFramework/` の自動生成enumは、セットアップで Auto Enum Generator をONにしたときに作られます。

```text
Assets/
├─ Settings/SymphonyFramework/
│  ├─ FeatureConfig.asset
│  ├─ SceneLoadConfig.asset
│  ├─ AudioConfig.asset
│  ├─ SaveDataConfig.asset
│  └─ DebugHUDConfig.asset
└─ Scripts/SymphonyFramework/
   ├─ SceneListEnum.cs
   ├─ TagsEnum.cs
   ├─ LayersEnum.cs
   ├─ AudioGroupTypeEnum.cs
   └─ SymphonyFramework.Enum.asmdef
```

主な設定場所:

- `Window > SymphonyFramework > Setup`: 使う機能の選択
- `Window > SymphonyFramework > Symphony Administrator`: 各機能の状態確認とenum生成
- `Project Settings > SymphonyFramework`: Debug HUD Shortcut、アセット保護、Partituraのログ設定
- `Project Settings > SymphonyFramework > Manuscript`: セーブデータローダーの選択と、Manuscriptパネルで管理する型の選択
- `SceneLoadConfig.asset`: 再生開始時のシーン初期化
- `AudioConfig.asset`: AudioMixerとグループ設定

asmdefを使うゲーム側コードは`SymphonyFramework`を参照してください。自動生成enumを直接使う場合だけ`SymphonyFramework.Enum`も追加します。旧名（`ServiceLocator`など）を使っている間は`SymphonyFramework.Obsolete`も追加してください。

## 解説動画とドキュメントの使い分け

Symphony Framework では、**解説動画** と **このドキュメント** で役割を分けています。

| 媒体 | 向いている用途 | 主に扱う内容 |
| --- | --- | --- |
| **解説動画**（2〜3分/本） | 全体の流れや概念を短時間で掴む | 課題の背景、音楽用語のコンセプト、図解による動作イメージ |
| **ドキュメント**（このサイト） | 実装中に必要な仕様を10秒で引いて解決する | 使い分け判断表、全公開API・例外仕様、実践レシピ、逆引きトラブルシュート |

ヘッダー右上の **検索（`Ctrl+K`）** から、型名・メソッド名・機能ID・例外名・日本語キーワードで全ページをオフライン検索できます。

## 機能ごとの使い方

| モジュール | 内容 |
| --- | --- |
| [Partitura](./Modules/Partitura.md) | 登録、取得、注入、Partitura パネル、ログ設定 |
| [Attacca](./Modules/Attacca.md) | 非同期ロード、進捗、初期化、Attacca パネル |
| [Suite](./Modules/Suite.md) | 複数シーンの依存定義、依存順ロード、単体ロードとの共存 |
| [Manuscript](./Modules/Manuscript.md) | 保存、ローダー、Manuscript設定、Manuscript パネル |
| [Sonority](./Modules/Sonority.md) | AudioSource取得、音量制御、AudioConfig |
| [Fermata](./Modules/Fermata.md) | ポーズ、通知、ポーズ対応待機、Fermata パネル |
| [Debug](./Modules/Debug.md) | `HUD`、`Logger`、`StopWatch`、ログのファイル出力 |
| [Utility](./Modules/Utility.md) | `SymphonyTask`、`Awaitable`、`Tween`、`StringUtil`、`ComponentUtil`、`VisualElement` |
| [Inspector属性](./Modules/InspectorAttributes.md) | `[ReadOnly]`、`[DisplayText]`、`[TagSelector]`、`[SceneNameSelector]`、`[SubclassSelector]` |

各モジュールの文書に、目的と範囲、使い分け、機能一覧、実践レシピ、APIリファレンス、うまくいかないとき、守ること、対応するEditor機能、確かめ方がまとまっています。利用者が使うための情報だけを載せ、フレームワーク内部のクラス構成は載せません。

## Editor・デバッグ支援

索引、設定ファイルの置き場、アセット保護、Editorの初期化は[Editor機能](./EditorTools.md)にあります。

| 機能 | 内容 |
| --- | --- |
| [Main Toolbar](./EditorTools.md#メインツールバー拡張) | 音符アイコン付き`Symphony Framework > Scene Init`から次回再生時の初期シーン処理を切り替える（Unity 6000.3以降） |
| [Symphony Administrator](./EditorTools.md#symphony-administrator) | Partitura、Attacca（Suiteを含む）、Manuscript、Fermata、Debug HUD、Auto Enum Generatorの状態確認 |
| [AutoEnumGenerator](./Modules/AutoEnumGenerator.md) | Scene、Tag、Layer、Audio Groupのenum生成 |
| [Asset Store Tools Packager](./Modules/AssetStoreToolsPackager.md) | Asset Store Toolsの出力、差分インポート、出力パイプライン |
| [Project Structure Tools](./Modules/ProjectStructureTools.md) | FolderGenerator、AssemblyGenerator、PackageLoader |
| [Build Validation](./Modules/BuildValidation.md) | UXML依存とフォント設定の手動・ビルド前検証。既定ではビルド時の検証は無効 |

Runtimeモジュールに紐づくEditor機能（Manuscript設定、Partituraのログ設定、`HUD`、`McpTools`、Inspector属性）は、上の[機能ごとの使い方](#機能ごとの使い方)から各モジュール文書を参照してください。

## サンプル

Package Managerから[`Samples~/Runtime`](../Samples~/Runtime)の各サンプルを利用プロジェクトへインポートできます。**インポートするまでプロジェクトには入りません。**

- `PartituraSample`: 登録、同期取得、非同期取得、Persistent登録
- `ManuscriptSample`: 複数データ型の編集、保存、再ロード、削除
- `AttaccaSample`: 追加ロード、Active Scene切り替え、アンロード
- `SuiteSample`: 依存順ロード、ブロック切り替え時の共有シーンの保持、単体ロードとの共存
- `FermataSample`: カテゴリーごとのポーズ切り替え、`IPausable`、ポーズ対応待機
- `SonoritySample`: AudioSource取得と音量制御
- `DebuggerSample`: Logger、HUD、StopWatch
- `ActionGameSample`: 全てのRuntimeモジュールを組み合わせた2Dアクションゲーム

### Action Game Sample

タイトルから2つのステージを遊び、記録を保存するまでを1本にまとめたサンプルです。機能ごとのサンプルを見た後に、組み合わせ方を確かめるために使います。

1. `Window > SymphonyFramework > Setup`で、全てのRuntimeモジュールを有効にします。
2. `ActionGameSample`シーンを開いてPlayします。
3. シーンが未登録の場合は、画面のボタンで登録してから、もう一度Playします。

| 見たいこと | 使うモジュール | ファイル |
| --- | --- | --- |
| タイトルから結果までの流れを1つのasyncメソッドで書く | `SymphonyTask` | `ActionGameSample_Controller` |
| HUDのシーンを残したままステージを切り替える | Attacca（Suite） | `ActionGameSample_Controller`の`EnterStageAsync` |
| ロードした画面へ状態と音を渡す | Partitura、Attacca | `ActionGameSample_Stage`、`ActionGameSample_Hud`、`ActionGameSample_Title` |
| 地形が揃うまで画面を明るくしない | Attaccaの`IInitializeAsync` | `ActionGameSample_Stage` |
| ゲームだけを止め、ポーズ画面は動かす | Fermata | `ActionGameSample_Player`、`ActionGameSample_Enemy` |
| 最高記録と音量を保存する | Manuscript | `ActionGameSample_SaveData` |
| AudioMixerのグループで音量を変える | Sonority | `ActionGameSample_Audio` |
| 実行中の状態とロード時間を見る | Debug | `ActionGameSample_Controller` |

AudioMixerに`BGM`と`SE`のグループが無い場合は、通常のAudioSourceで鳴らします。画像と音は外部の素材を使わずに作ったもので、CC0として自由に使えます。

## ドキュメント

### 全体文書

| 文書 | 内容 |
| --- | --- |
| [Editor機能](./EditorTools.md) | Symphony Frameworkが追加するEditor拡張の索引 |
| [パッケージ構成・クラス図](./Architecture.md) | アセンブリ、公開の入口と拡張点、起動と終了の順序 |
| [6.x から 7.0.0 への移行](./Migration7.md) | 名前の対応、挙動が変わった点、自動で移行されるもの |
| [非推奨APIと削除予定](./Deprecations.md) | `[Obsolete]` を付けたAPIと、その移行先 |
| [変更履歴](../CHANGELOG.md) | バージョンごとの追加・変更・修正 |

### AIエージェント向け

| 文書 | 内容 |
| --- | --- |
| [API索引](./AgentUsage.md) | namespaceと入口の型から読むべきモジュール文書を引く |
| [利用コードの検証手順](./AgentVerification.md) | 利用側プロジェクトで書いたコードの確認手順 |

常時守るルールは、パッケージルートの [AGENTS.md](../AGENTS.md) にあります。

### ブラウザ版と正本について

- 同じ内容をブラウザで読めるHTMLが`Documentation~/Html/`にあります。**Unityから`Window > SymphonyFramework > Documentation`を選ぶとこのページのHTMLがブラウザで開きます。** Project Settingsの各画面にある`ドキュメント`からは、その画面に対応するモジュール文書が開きます。
- **正本はMarkdownで、HTMLは生成物です。** 内容の修正は`Assets/SymphonyFramework/Documentation~/`のMarkdownへ行い、`python scripts/build_module_docs.py`で再生成してください。
- 関連資料: [Symphony Framework Document（Notion）](https://lying-foxglove-81a.notion.site/Symphony-Framework-Document-19b7c2c6cc02806b9b97cb8a97c9f11a?pvs=74) / [開発用リポジトリ（SymphonyWorkspace）](https://github.com/HIBIKI5201/SymphonyWorkspace)

## コントリビューター

- [5unad0ke1](https://github.com/5unad0ke1)

## 参考・謝辞

- [Unity SerializeReferenceExtensions（mackysoft）](https://github.com/mackysoft/Unity-SerializeReferenceExtensions)
- [UniRx（neuecc）](https://github.com/neuecc/UniRx)（今後の機能実装で参考予定）
- [DOTween（Demigiant）](https://assetstore.unity.com/packages/tools/animation/dotween-hotween-v2-27676)
- [SRDebugger（Stompy Robot）](https://www.stompyrobot.uk/tools/srdebugger/)

## ライセンス

Copyright (c) 2026 HIBIKI_5201

このプロジェクトはMIT Licenseで公開されています。詳細は[LICENSE.md](../LICENSE.md)を参照してください。
