# Symphony Framework

Symphony Framework は、Unity ゲームで何度も作ることになる「サービス共有・シーン遷移・複数シーン束ね・セーブ・オーディオ・ポーズ・デバッグ」を、一貫した API で扱えるようにまとめたフレームワークです。

最初のシーンより前に自動で初期化されるため、専用の Bootstrap シーンや Manager プレハブを用意せず、必要な機能から使い始められます。

- **対応 Unity**: Unity 6（6000.0）以降
- 現在のバージョン: **7.11.2**（6.x から上げる場合は [移行ガイド](./Migration7.md)）
- **ライセンス**: MIT

:::cards
- [15 分で動かすクイックスタート](./QuickStart.md) — UPM 導入からサービス共有・シーン遷移・BGM 再生・HUD 確認まで 0→1 で完走
- [2D アクションサンプル解説](./SamplesGuide.md) — 全 Runtime モジュール統合サンプル（5 シーン構成）の構造を解剖
- [全体像・音楽用語マップ](./GlossaryAndArchitecture.md) — Partitura / Attacca / Suite / Stretto 等の対応表と全体連携図
- [逆引き実践レシピ集](./Recipes.md) — フェード遷移・ポーズ連携・セーブ暗号化など複数モジュール横断パターン
:::

> [!TIP]
> ヘッダー右上の **検索（`Ctrl+K` / `⌘+K` / `/`）** から、型名・メソッド名・機能 ID・例外名・日本語キーワードで全ページをオフライン検索できます。

## 全体像とモジュール連携

各モジュールは独立して使えますが、次のように組み合わせることで「ロード完了＝依存注入と初期化完了＝すぐ遊べる状態」を保証できます。用語の意味と詳細なシーケンスは [全体像・音楽用語マップ](./GlossaryAndArchitecture.md) にまとめています。

```mermaid
flowchart LR
  Boot["Orchestrator (自動初期化)"] --> Core["Partitura (共有・DI)"]
  Boot --> Scene["Attacca + Suite (シーン管理)"]
  Boot --> Save["Manuscript (セーブ)"]
  Boot --> Audio["Sonority (オーディオ)"]
  Boot --> Pause["Fermata (ポーズ)"]
  Boot --> Dbg["Debug (HUD / Logger / StopWatch)"]
  Scene -->|"ロード時に自動注入"| Core
  Scene -->|"完了前に待機"| Init["IInitializeAsync"]
```

## インストールと初期設定

### 1. Unity Package Manager から導入する

Unity で `Window > Package Manager` を開き、`+ > Install package from git URL...` へ次の URL を入力します。

```text
https://github.com/HIBIKI5201/SymphonyFramework.git
```

`Packages/manifest.json` へ直接追加する場合は、バージョン固定（`#v7.11.2`）も指定できます。

```json
{
  "dependencies": {
    "symphonyframework": "https://github.com/HIBIKI5201/SymphonyFramework.git#v7.11.2"
  }
}
```

### 2. Setup ウィンドウで使う機能を有効にする

> [!IMPORTANT]
> **新しく導入したプロジェクトでは、全ての機能が無効の状態で始まります。** 導入後のコンパイルが終わると `Symphony Framework Setup` ウィンドウが開くので、使う機能を ON にして `適用して閉じる` を押してください。選ばなかった機能は初期化されず、呼び出すと `NotInitializedException` になります。後から `Window > SymphonyFramework > Setup` で変更できます。

7.0.0 以前から使っているプロジェクトを更新した場合は、全ての機能が有効のまま移行し、ウィンドウは開きません。

:::details 依存パッケージ・Assets 直接配置・自動生成フォルダ構成
#### 依存パッケージ（UPM が自動解決）

| パッケージ | バージョン | 用途 |
| --- | --- | --- |
| Addressables | `2.9.1` | UI Toolkit アセットの非同期ロード |
| Input System | `1.18.0` | Debug HUD の Shortcut |
| Newtonsoft Json | `3.2.2` | Save Data、診断、Asset Store Tools の JSON 処理 |
| Test Framework | `1.6.0` | パッケージ同梱テスト |
| Audio / IMGUI / JSON Serialize / UIElements modules | `1.0.0` | Framework が直接使用する Unity 組み込み Module |

#### Assets として直接配置する場合

ソースを直接配置する場合は、フレームワークのルートを `Assets/SymphonyFramework` にしてください。Editor 拡張のパス判定とアセット保護がこの配置を前提とするため、フォルダ名は変更しないでください。

#### 導入後に自動生成されるファイル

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

asmdef を使うゲーム側コードは `SymphonyFramework` を参照してください。自動生成 enum を直接使う場合だけ `SymphonyFramework.Enum` も追加します。旧名（`ServiceLocator` など）を使っている間は `SymphonyFramework.Obsolete` も追加してください。
:::

## モジュール一覧

各モジュール文書には、解決する課題（Before/After）、最小構成クイックスタート、利用フロー図解、実践レシピ、API リファレンス、トラブルシューティングがまとまっています。

### コアモジュール

:::cards
- [Partitura](./Modules/Partitura.md) — シーン跨ぎのサービス登録・取得・`IInjectable` 自動注入・コンストラクタ注入
- [Attacca](./Modules/Attacca.md) — `Movimento` / `Stretto` による非同期ロード、順序付き切替、`IInitializeAsync` 待機
- [Suite](./Modules/Suite.md) — `SuiteAsset` の `Depends On` 依存順ロードと共有シーン保持カウント
- [Manuscript](./Modules/Manuscript.md) — 型単位のセーブデータキャッシュ、破損復旧、`LoaderStrategy` 差し替え
- [Sonority](./Modules/Sonority.md) — AudioMixerGroup ごとの音源管理、キー再生、0〜1 比率の音量制御
- [Fermata](./Modules/Fermata.md) — カテゴリー別ポーズ、`IPausable` 通知、ポーズ追従待機
- [Debug](./Modules/Debug.md) — Development HUD、`Logger` ファイル出力、`StopWatch`、`McpTools`
:::

### 開発支援・ユーティリティ

:::cards
- [Utility](./Modules/Utility.md) — `SymphonyTask`、`Awaitable`、`Tween`、`StringUtil`、`ComponentUtil`、`VisualElement`
- [Inspector属性](./Modules/InspectorAttributes.md) — `[ReadOnly]`、`[DisplayText]`、`[TagSelector]`、`[SceneNameSelector]`、`[SubclassSelector]`
- [AutoEnumGenerator](./Modules/AutoEnumGenerator.md) — Scene / Tag / Layer / Audio Group の自動 enum 生成と予約語エスケープ
:::

### 配布・構成・ビルド検証

:::cards
- [Asset Store Tools Packager](./Modules/AssetStoreToolsPackager.md) — 出力パイプライン、リビジョン記録、差分 `.unitypackage` インポート
- [Project Structure Tools](./Modules/ProjectStructureTools.md) — `FolderGenerator`、`AssemblyGenerator`、`PackageLoader`
- [Build Validation](./Modules/BuildValidation.md) — UXML/USS 依存とフォント設定の手動・CI・ビルド前検証
:::

## Editor 機能・サンプル・各種ガイド

| カテゴリ | 文書 | 内容 |
| --- | --- | --- |
| Editor 横断 | [Editor機能](./EditorTools.md) | 索引、設定アセット置き場、アセット保護、CLI 実行 |
| Editor 画面 | [Symphony Administrator](./EditorTools.md#symphony-administrator) | 全 Runtime / Editor パネルを一元確認する管理ウィンドウ |
| Toolbar | [Main Toolbar 拡張](./EditorTools.md#メインツールバー拡張) | 音符アイコンから次回再生時の `Scene Init` を切替（Unity 6000.3+） |
| サンプル | [2D アクションサンプル解説](./SamplesGuide.md) | `ActionGameSample` と単機能 7 サンプルの導入・解説 |
| 実践集 | [逆引きレシピ](./Recipes.md) | 複数モジュールを跨ぐゲーム開発パターン集 |
| 全体設計 | [パッケージ構成・アセンブリ](./Architecture.md) | アセンブリ構成、起動と終了順、シーンロード連携 |
| 移行 | [6.x から 7.0.0 への移行](./Migration7.md) | 名前空間・型の対応、自動移行、破壊的変更 |
| 廃止予定 | [非推奨 API と削除予定](./Deprecations.md) | `[Obsolete]` を付けた API と移行先 |
| 履歴 | [変更履歴](../CHANGELOG.md) | バージョンごとの追加・変更・修正 |
| AI 連携 | [API 索引](./AgentUsage.md) / [検証手順](./AgentVerification.md) | AI エージェント向けの入口索引と Play Mode 検証手順（常時ルールは [AGENTS.md](../AGENTS.md)） |

## ブラウザ版と正本について

- 同じ内容をブラウザで読める HTML が `Documentation~/Html/` にあります。**Unity から `Window > SymphonyFramework > Documentation` を選ぶとこのページが開きます。**
- **正本は Markdown で、HTML は生成物です。** 修正は `Assets/SymphonyFramework/Documentation~/` の Markdown へ行い、`python scripts/build_module_docs.py` で再生成してください。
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

このプロジェクトは MIT License で公開されています。詳細は [LICENSE.md](../LICENSE.md) を参照してください。
