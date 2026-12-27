# Symphony Frameworkの構成

利用側のコードから見たパッケージ構成・アセンブリ依存・起動／終了順序をまとめています。音楽用語のチートシートとゲームループの俯瞰図は [全体像・音楽用語マップ](./GlossaryAndArchitecture.md)、モジュールごとの使い方は [Modules/](./Modules/Partitura.md) を参照してください。

## アセンブリ

```mermaid
flowchart LR
  Editor["SymphonyFramework.Editor (Editor専用)"] --> Runtime["SymphonyFramework"]
  Runtime --> Core["SymphonyFramework.Core"]
  Enum["SymphonyFramework.Enum (自動生成)"] --> Runtime
  Obs["SymphonyFramework.Obsolete (8.0.0で削除)"] -.-> Runtime
```

| アセンブリ | 内容 | 利用側からの参照 |
| --- | --- | --- |
| `SymphonyFramework` | Runtime API、Component、設定型、Utility | 参照する |
| `SymphonyFramework.Enum` | Scene / Tag / Layer / Audio Group とポーズカテゴリー interface | 生成物を使う場合だけ参照する |
| `SymphonyFramework.Obsolete` | 旧名 Facade の転送専用（8.0.0 で削除） | 旧名を使っている間だけ参照する |
| `SymphonyFramework.Core` | Runtime と Editor が共有する定数と基盤 | 通常は不要 |
| `SymphonyFramework.Editor` | 設定画面、管理ウィンドウ、Drawer、Generator | Editor 用 asmdef から必要なときだけ |

> [!WARNING]
> Runtime のコードから `SymphonyFramework.Editor` や `SymphonyFramework.Enum` を参照しないでください。

## パッケージのディレクトリ

```text
SymphonyFramework/
├─ Core/                    Runtime／Editor 共通の定数と基盤
├─ Runtime/                 Player ビルドへ含まれる機能
│  ├─ Attacca/             Attacca（シーンロード）
│  ├─ Attribute/           Inspector 属性
│  ├─ Composition/         起動と終了の順序
│  ├─ Configs/             設定アセット
│  ├─ Debug/               HUD、Logger、StopWatch
│  ├─ Exception/           共通の例外
│  ├─ Fermata/             Fermata（ポーズ）
│  ├─ Interface/           共通の公開契約
│  ├─ Manuscript/          Manuscript（セーブ）
│  ├─ Obsolete/            旧名からの転送（8.0.0 で削除）
│  ├─ Partitura/           Partitura（Service Locator）
│  ├─ Sonority/            Sonority（AudioSource と音量）
│  ├─ Suite/               Suite の型と内部実装（操作は Attacca）
│  └─ Utility/             SymphonyTask、Awaitable、Tween 等
├─ Editor/                  Editor 専用 UI、Drawer、Generator
├─ Generators/              注入コード生成 Source Generator
├─ Samples~/Runtime/        Package Manager から導入する利用例
├─ Tests/                   EditMode／PlayMode テスト
└─ Documentation~/         利用者向け文書
```

**各フォルダの `Internal/` は公開 API ではありません。** 利用側コードは依存しないでください。

## 公開の入口と拡張点

主要な機能は static な Facade から使います（`new` や `.Instance` は使いません）。

| モジュール | 入口（Facade） | 利用側が実装・継承する型 |
| --- | --- | --- |
| [Partitura](./Modules/Partitura.md) | `Partitura` | `IInjectable<T...>` |
| [Attacca](./Modules/Attacca.md) | `Attacca` | `IInitializeAsync` |
| [Suite](./Modules/Suite.md)（Attacca の機能） | `Attacca` | `SuiteAsset` |
| [Manuscript](./Modules/Manuscript.md) | `Manuscript` | `Content`、`LoaderStrategy` |
| [Sonority](./Modules/Sonority.md) | `Sonority` | `IAudioOutputPort`（差し替え時のみ） |
| [Fermata](./Modules/Fermata.md) | `Fermata` | `IPausable` と派生カテゴリー |

照会 API が返す `RegistrationInfo`、`LoadInfo`、`SuiteInfo`、`EntryInfo`、`Info` は取得時点のスナップショットです。`SceneLoadConfig` / `AudioConfig` / `SaveDataConfig` は `internal` のため、Inspector または Project Settings から設定します。

## 起動と終了

`Orchestrator` が自動で初期化するため、Bootstrap 用 GameObject やシーンは不要です。

```mermaid
flowchart LR
  Pre["前回状態破棄 + 常駐オブジェクト生成"] --> Save["1. Manuscript"]
  Save --> Pause["2. Fermata"]
  Pause --> DI["3. Partitura"]
  DI --> Scene["4. Attacca"]
  Scene --> Audio["5. Sonority"]
  Audio --> HUD["6. Debug HUD"]
  HUD --> Init["SceneLoadConfig 初期シーン/Suite ロード"]
```

1. 最初のシーンのロード前に、前回の状態を破棄して常駐オブジェクトを作成。
2. **Save → Pause → Partitura → Scene → Audio → Debug HUD** の順で初期化（`FeatureConfig` で OFF にしたモジュールはスキップ、[セットアップ](./EditorTools.md#セットアップ)）。
3. 最初のシーンロード後に、`SceneLoadConfig` の初期シーン／初期 Suite 処理を実行。
4. Play Mode 終了時は**初期化と逆の順**で解放（Domain Reload 無効環境でも安全）。

## シーンロード時の連携

```mermaid
flowchart LR
  S1["1. 非同期ロード (Additive)"] --> S2["2. ルートへ IInjectable 注入 (Partitura)"]
  S2 --> S3["3. IInitializeAsync 完了待機"]
  S3 --> S4["4. 優先度評価で Active Scene 決定・完了"]
```

2 か 3 で失敗すると `InitializationException` が投げられます。`CrossLoadAsync`（`Overlap` 以外）と `LoadSceneMode.Single` では、4 の Active Scene 決定を先に行い、対象シーンを起こしてから 2 と 3 へ進みます。
