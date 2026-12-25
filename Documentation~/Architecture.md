# Symphony Frameworkの構成

この文書は、利用側のコードから見たパッケージの構成です。どのアセンブリを参照し、どの型を入口にし、何が自動で動くかをまとめています。モジュールごとの使い方は[Modules/](./Modules/)を参照してください。

## アセンブリ

| アセンブリ | 内容 | 利用側からの参照 |
| --- | --- | --- |
| `SymphonyFramework` | Runtime API、Component、設定型、Utility | 参照する |
| `SymphonyFramework.Enum` | プロジェクトのScene、Tag、Layer、Audio Groupとポーズカテゴリーのinterface（`IPausable` 継承のため `SymphonyFramework` を片方向参照） | 生成物を使う場合だけ参照する |
| `SymphonyFramework.Obsolete` | 旧名の Facade からの転送だけを持つ。8.0.0 で削除 | 旧名を使っている間だけ参照する |
| `SymphonyFramework.Core` | RuntimeとEditorが共有する定数と基盤 | 通常は不要 |
| `SymphonyFramework.Editor` | 設定画面、管理ウィンドウ、Drawer、Generator。Playerビルドには含まれない | Editor用asmdefから必要なときだけ |

Runtimeのコードから`SymphonyFramework.Editor`や`SymphonyFramework.Enum`を参照しないでください。

## パッケージのディレクトリ

```text
SymphonyFramework/
├─ Core/                    Runtime／Editor共通の定数と基盤
├─ Runtime/                 Playerビルドへ含まれる機能
│  ├─ Attacca/             Attacca（シーンロード）
│  ├─ Attribute/           Inspector属性
│  ├─ Composition/         起動と終了の順序
│  ├─ Configs/             設定アセット
│  ├─ Debug/               HUD、Logger、StopWatch
│  ├─ Exception/           共通の例外
│  ├─ Fermata/             Fermata（ポーズ）
│  ├─ Interface/           共通の公開契約
│  ├─ Manuscript/          Manuscript（セーブ）
│  ├─ Obsolete/            旧名からの転送（SymphonyFramework.Obsolete アセンブリ）。8.0.0 で削除
│  ├─ Partitura/           Partitura（Service Locator）
│  ├─ Sonority/            Sonority（AudioSourceと音量）
│  ├─ Suite/               Suiteの型と内部実装（操作の入口は Attacca）
│  └─ Utility/             SymphonyTask、Awaitable、Tween、文字列等の補助
├─ Editor/                  Editor専用UI、Drawer、Generator
├─ Generators/              注入コードを生成するSource Generator（コンパイル時だけ使う）
├─ Samples~/Runtime/        Package Managerから導入する利用例
├─ Tests/                   EditMode／PlayModeテスト
└─ Documentation~/         利用者向けの文書（Modules/にモジュール別文書）
```

**各フォルダの`Internal/`は公開APIではありません。** 利用側のコードは`Internal/`の型に依存しないでください。

## 公開の入口と拡張点

主要な機能はstaticなFacadeから使います。`new`や`.Instance`は使いません。

| モジュール | 入口（Facade） | 利用側が実装・継承する型 |
| --- | --- | --- |
| [Partitura](./Modules/Partitura.md) | `Partitura` | `IInjectable<T...>` |
| [Attacca](./Modules/Attacca.md) | `Attacca` | `IInitializeAsync` |
| [Suite](./Modules/Suite.md)（Attaccaの機能） | `Attacca` | `SuiteAsset`（アセットとして作る） |
| [Manuscript](./Modules/Manuscript.md) | `Manuscript` | `Content`、`LoaderStrategy` |
| [Sonority](./Modules/Sonority.md) | `Sonority` | `IAudioOutputPort`（音を鳴らす仕組みを差し替える場合だけ） |
| [Fermata](./Modules/Fermata.md) | `Fermata` | `IPausable`とその派生カテゴリー |

照会APIが返す`RegistrationInfo`、`LoadInfo`、`SuiteInfo`、`EntryInfo`、`Info`は、取得した時点のスナップショットです。後から状態が変わっても値は変わりません。

`SceneLoadConfig`、`AudioConfig`、`SaveDataConfig`は`internal`です。InspectorかProject Settingsから設定し、型として参照しないでください。

## 起動と終了

`Orchestrator`が自動で初期化します。利用側でBootstrap用のGameObjectやシーンを作る必要はありません。

1. 最初のシーンのロード前に、前回の状態を破棄し、常駐用のオブジェクトを作る。
2. Save → Pause → Partitura → Scene → Audio → Debug HUD の順に初期化する。**セットアップでOFFにしたモジュールは飛ばす**（`FeatureConfig`。詳しくは [EditorTools.md の「セットアップ」](./EditorTools.md#セットアップ)）。
3. 最初のシーンのロード後に、`SceneLoadConfig`の設定でシーンの管理を始める。Attaccaが無効ならこの手順は行わない。
4. Play Modeを終えると、初期化と逆の順に解放する。

Domain Reloadを無効にしていても、状態は次のPlay Modeへ持ち越されません。初期化前や解放後に呼んだときの動きは、各モジュール文書の「うまくいかないとき」にあります。

## シーンロード時の連携

`Attacca`でロードしたシーンは、次の順で準備されます。

1. シーンを非同期でロードする。
2. ルートGameObjectのうち`IInjectable<T...>`を実装したものへ、`Partitura`から依存を注入する。
3. `IInitializeAsync`を実装したものの`InitializeAsync`を待つ。
4. 優先度を評価してActive Sceneを決め、ロードを完了する。

2か3で失敗すると`InitializationException`になります。`Attacca.CrossLoadAsync`で切り替えるときは、4のActive Sceneの決定を先に行い、次のシーンを起こしてから2と3へ進みます（`Overlap`は2と3の後に決めます）。`LoadSceneMode.Single`のロードも、Active Sceneの決定を先に行います。

この連携が必要なシーンでは`SceneManager.LoadScene`を直接使わず、`Attacca`を入口にしてください。
