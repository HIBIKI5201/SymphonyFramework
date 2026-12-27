# 全体像・音楽用語マップ

Symphony Framework は、Unity ゲーム開発で繰り返し現れる「サービス共有・シーン遷移・複数シーン束ね・セーブ・オーディオ・ポーズ」を、音楽の用語になぞらえた一貫した語彙でまとめたフレームワークです。

このページでは **音楽用語と一般的な開発用語の対応** と、**ゲーム起動からインゲーム・保存までを貫く全体連携図** を 1 枚で確認できます。

## 音楽用語チートシート

| 名前 | 語源（音楽） | 一般的な開発用語 | 一言での役割 | 詳細 |
| --- | --- | --- | --- | --- |
| `Partitura` | 総譜（スコア） | Service Locator / 軽量 DI | シーンを跨いでサービスや Component を登録・取得・自動注入する | [Partitura](./Modules/Partitura.md) |
| `Attacca` | 切れ目なく次へ | 非同期シーン遷移マネージャー | ロード・アンロード・依存注入・初期化待機・Active Scene 切替を一本化する | [Attacca](./Modules/Attacca.md) |
| `Movimento` | 楽章 | シーンロード要求（値型） | 1 つのシーン名と Active 優先度を組にした `readonly struct` | [Attacca](./Modules/Attacca.md) |
| `Stretto` | 重なり合う導入 | シーン切替指定・順序制御 | 前後のシーンと切替順序（`LoadFirst` 等）を組にした `readonly struct` | [Attacca](./Modules/Attacca.md) |
| `Suite` | 組曲 | シーン依存グラフ・ブロック定義 | 複数シーンの `Depends On` 依存順と共有保持カウントを `SuiteAsset` で定義する | [Suite](./Modules/Suite.md) |
| `Manuscript` | 自筆譜 | 型単位セーブデータ管理 | 型ごとのキャッシュ、`LoadAsync` / `SaveAsync`、差し替え可能な `LoaderStrategy` | [Manuscript](./Modules/Manuscript.md) |
| `Sonority` | 響き | AudioMixer 連動オーディオ管理 | AudioMixerGroup ごとの音源管理、キー再生、0〜1 比率での音量制御 | [Sonority](./Modules/Sonority.md) |
| `Fermata` | 延長記号（一時停止） | カテゴリー別ポーズ管理 | `IPausable` 派生カテゴリーごとの停止・再開とポーズ追従待機・Tween | [Fermata](./Modules/Fermata.md) |
| `Orchestrator` | 指揮者・統括役 | 自動 Bootstrap（内部機構） | 最初のシーンより前に各モジュールを自動初期化・終了する | [Architecture](./Architecture.md) |

> [!TIP]
> 音楽用語を覚える必要はありません。表の「一般的な開発用語」と対応付ければ、設計上の責務がそのまま見えてきます。なお、6.x の旧名（`ServiceLocator` / `SceneLoader` / `SaveStore` 等）からの移行対応は [Migration7.md](./Migration7.md) を参照してください。

## ゲームループ全体連携図

### モジュール間の関係（全体像）

```mermaid
flowchart LR
  Boot["Orchestrator (自動初期化)"] --> Save["Manuscript (セーブ)"]
  Boot --> Pause["Fermata (ポーズ)"]
  Boot --> DI["Partitura (サービス共有)"]
  Boot --> Scene["Attacca (シーン遷移)"]
  Boot --> Audio["Sonority (オーディオ)"]
  Boot --> Dbg["Debug (HUD / Logger / StopWatch)"]

  Suite["Suite (SuiteAsset 依存定義)"] -.->|"依存順ロード・保持"| Scene
  Enum["AutoEnumGenerator (生成 Enum)"] -.->|"型安全キー"| Scene
  Enum -.->|"グループ名"| Audio
  Scene -->|"ルートへ自動注入"| DI
  Scene -->|"完了前に待機"| Init["IInitializeAsync"]
  Pause -.->|"ポーズ連動 Tween"| Util["Utility (SymphonyTask / Tween / Awaitable)"]
  Save -.->|"LoaderStrategy 差し替え"| Util
```

### 起動〜タイトル〜インゲーム〜保存の標準シーケンス

```mermaid
sequenceDiagram
  autonumber
  participant O as Orchestrator
  participant M as Manuscript
  participant P as Partitura
  participant A as Attacca / Suite
  participant S as 新シーン (Stage)
  participant F as Fermata / Sonority

  O->>O: Play 開始前に有効モジュールを自動初期化
  Note over O: Save → Pause → Partitura → Scene → Audio → Debug HUD
  O->>M: LoadAsync でセーブデータ復元
  M-->>P: Register(saveData, Scene)
  P->>A: LoadAsync(SuiteAsset または Movimento)
  A->>S: Additive ロード（必要なら眠らせてロード）
  A->>S: Partitura から IInjectable へ自動注入
  A->>S: IInitializeAsync.InitializeAsync() 完了待機
  A-->>P: Active Scene 決定・ロード完了通知
  Note over S,F: インゲーム中：Fermata でカテゴリー別ポーズ / Sonority で音量制御
  S->>M: 記録更新時に SaveAsync
```

> [!IMPORTANT]
> **Bootstrap シーンや常駐 Manager プレハブを自分で作る必要はありません。** `Orchestrator` が最初のシーンのロード前に自動で初期化し、Play Mode 終了時には逆順で解放します（Domain Reload 無効でもゴースト参照が残りません）。

## やりたいことから選ぶ逆引きマップ

| やりたいこと | 使うモジュール | 代表的な入口 API |
| --- | --- | --- |
| シーン跨ぎで状態やサービスを共有したい | [Partitura](./Modules/Partitura.md) | `Partitura.Register` / `Get` / `TryGet` / `IInjectable` |
| 非同期でシーンを読み込み、初期化完了を待ちたい | [Attacca](./Modules/Attacca.md) | `Attacca.LoadAsync` / `CrossLoadAsync` / `IInitializeAsync` |
| HUD を残したままステージだけ入れ替えたい | [Suite](./Modules/Suite.md) | `SuiteAsset` + `Attacca.CrossLoadAsync` |
| セーブデータを型単位で読み書き・破損復旧したい | [Manuscript](./Modules/Manuscript.md) | `Manuscript.LoadWithResultAsync` / `SaveAsync` / `LoaderStrategy` |
| AudioMixer と連携して音量スライダーを作りたい | [Sonority](./Modules/Sonority.md) | `Sonority.TryGetSource` / `Play` / `SetVolume` |
| BGM や UI は止めず、敵と演出だけ止めたい | [Fermata](./Modules/Fermata.md) | `Fermata.SetPause<TCategory>` / `WaitForSecondsAsync` |
| FPS・保持シーン・処理時間を画面で確認したい | [Debug](./Modules/Debug.md) | `HUD.AddText` / `Logger` / `StopWatch` / `McpTools` |
| 割り当てを抑えた async やポーズ連動 Tween が欲しい | [Utility](./Modules/Utility.md) | `SymphonyTask` / `Awaitable` / `Tween.PausableTweening` |
| Inspector の文字列入力ミスを無くしたい | [InspectorAttributes](./Modules/InspectorAttributes.md) | `[ReadOnly]` / `[TagSelector]` / `[SceneNameSelector]` / `[SubclassSelector]` |
| シーン名・タグ・Audio グループを enum 化したい | [AutoEnumGenerator](./Modules/AutoEnumGenerator.md) | `SceneListEnum` / `TagsEnum` / `LayersEnum` / `AudioGroupTypeEnum` |

## 関連ドキュメント

- [クイックスタート](./QuickStart.md) — 15 分で最小構成を動かす 0→1 チュートリアル
- [2D アクションサンプル解説](./SamplesGuide.md) — 全モジュール統合サンプル `ActionGameSample` の解剖
- [逆引きレシピ](./Recipes.md) — 複数モジュールを組み合わせた実践コード集
- [Architecture.md](./Architecture.md) — アセンブリ構成・起動終了順・ディレクトリ構造
- [EditorTools.md](./EditorTools.md) — `Setup`、`Symphony Administrator`、CLI 連携の全体像
