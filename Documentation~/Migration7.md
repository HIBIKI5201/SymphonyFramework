# 6.x から 7.0.0 への移行

7.0.0 は、名前空間・アセンブリ・主要な型の名前をそろえ直したメジャー更新です（#227）。この文書は、**6.x（main 配布最終版 6.15.2）から 7.0.0+ へ直接上げる**手順と対応表をまとめます。

## 先に結論

1. 更新前にコミット／バックアップを取る。
2. パッケージを上げて Unity を開く。多くの旧 Facade は警告（`CS0618`）付きでそのままコンパイルできます（自前 asmdef では参照へ **`SymphonyFramework.Obsolete`** を追加）。
3. 名前空間だけ移った型と `SceneBlock*` → `Suite*` は **`Tools > SymphonyFramework > Migrate 6.x Names`** で一括書き換えする。
4. 設定アセット・セーブデータ・`SuiteAsset`・ポーズカテゴリーは自動引き継ぎ／自動移行される。
5. 警告（`CS0618`）を解消すれば 8.0.0 へ安全に上げられます（転送用の旧名は **8.0.0 で削除**）。

## 主要 API の Before / After 比較

:::tabs
:::tab Partitura（旧 ServiceLocator）
```csharp
// 7.x（推奨）
using SymphonyFramework.PartituraModule;
Partitura.Register(this, LifetimeEnum.Scene);
var service = Partitura.Get<GameSession>();
bool found = Partitura.TryGet(out GameSession opt);

// 6.x（Obsolete / 8.0.0 削除）
// using SymphonyFrameWork.System.ServiceLocate;
// ServiceLocator.RegisterInstance(this, LocateTypeEnum.Locator);
// var service = ServiceLocator.GetRequiredInstance<GameSession>();
// var opt = ServiceLocator.GetInstance<GameSession>();
```
:::tab Attacca（旧 SceneLoader）
```csharp
// 7.x（推奨）
using SymphonyFramework.AttaccaModule;
Movimento request = new("Game", priority: 10);
await Attacca.LoadAsync(request, progress, token: destroyCancellationToken);

// 6.x（Obsolete / 8.0.0 削除）
// using SymphonyFrameWork.System.SceneLoad;
// await SceneLoader.LoadSceneAsync(new SceneLoadRequest("Game", 10), action);
```
:::tab Manuscript（旧 SaveStore）
```csharp
// 7.x（推奨）
using SymphonyFramework.ManuscriptModule;
public sealed class PlayerData : Content { public int Score; }
var data = await Manuscript.LoadAsync<PlayerData>();
await Manuscript.SaveAsync<PlayerData>();

// 6.x（Obsolete / 8.0.0 削除）
// using SymphonyFrameWork.System.SaveSystem;
// public sealed class PlayerData : SaveDataContent { public int Score; }
// var data = await SaveStore.LoadAsync<PlayerData>();
```
:::tab Sonority / Fermata
```csharp
// 7.x（推奨）
using SymphonyFramework.SonorityModule;
using SymphonyFramework.FermataModule;
AudioSource bgm = Sonority.GetSource("BGM");
Sonority.SetVolume("BGM", 0.5f);
Fermata.SetPauseAll(true);

// 6.x（Obsolete / 8.0.0 削除）
// AudioSource bgm = AudioManager.GetAudioSource("BGM");
// AudioManager.VolumeSliderChanged("BGM", 0.5f);
// PauseManager.Pause = true;
```
:::

## 破壊的変更・自動移行しないもの

> [!WARNING]
> **次の箇所はコンパイルエラーや挙動差が出ます。** 移行後に必ず確認してください。
> - 自前 asmdef からの名前参照（`SymphonyFrameWork*` → `SymphonyFramework*`、`PauseCategory` → `Enum`）
> - `IInjectable<T>` の明示的実装（`void IInjectable<Foo>.Inject(...)`）→ `using SymphonyFramework.PartituraModule;` へ変更
> - 旧 `SaveDataLoaderStrategy` と新 `Content` の混在 → データとローダーを同時に移行
> - 旧 `SaveStore.GetEntries()` と同じく `Manuscript.GetEntries()` は未初期化で `NotInitializedException`
> - `Attacca.UnloadAsync` は Suite 保持シーンを落とせず `false` を返す

## 名前空間の対応

| 6.x | 7.0.0 | 主な型 |
| --- | --- | --- |
| `SymphonyFrameWork` | `SymphonyFramework` / `.Utility` | `IGameObject`、`ComponentUtil`、`StringUtil` |
| `SymphonyFrameWork.Attribute` | `SymphonyFramework.Attribute` | Inspector 属性 |
| `SymphonyFrameWork.Debugger` / `.HUD` / `.Logger` | `SymphonyFramework.Debugger` | `Logger`、`HUD`、`StopWatch`、`LogKindEnum` |
| `SymphonyFrameWork.Editor.Debugger` / `.Logger` | `SymphonyFramework.Editor.Debugger` | `McpTools` |
| `SymphonyFrameWork.Utility` | `SymphonyFramework.Utility` | `Awaitable`、`Tween`、`VisualElement` |
| `SymphonyFrameWork.System.ServiceLocate` | `SymphonyFramework.PartituraModule` | `Partitura`、`Component`、`PartituraReference<T>` |
| `SymphonyFrameWork.System.SceneLoad` | `SymphonyFramework.AttaccaModule` | `Attacca`、`Movimento`、`Stretto`、`LoadInfo` |
| `SymphonyFrameWork.System.SceneBlock` | `SymphonyFramework.SuiteModule` | `SuiteAsset`（操作は `Attacca`） |
| `SymphonyFrameWork.System.SaveSystem` | `SymphonyFramework.ManuscriptModule` | `Manuscript`、`Content`、`LoaderStrategy` |
| `SymphonyFrameWork.System`（Audio） | `SymphonyFramework.SonorityModule` | `Sonority` |
| `SymphonyFrameWork.System`（Pause） | `SymphonyFramework.FermataModule` | `Fermata`、`IPausable`、`Info` |

:::details 型とメンバーの完全対応表・挙動変更点・自動移行一覧
#### Core / Debug / Utility / Editor
| 6.x | 7.0.0 |
| --- | --- |
| `SymphonyConstant` / `EditorSymphonyConstant` | `Constant` / `EditorConstant` |
| `SymphonyAwaitable` / `SymphonyTween` / `SymphonyVisualElement` | `Awaitable` / `Tween` / `VisualElement` |
| `SymphonyComponentUtil` / `SymphonyStringUtil` | `ComponentUtil` / `StringUtil` |
| `SymphonyDebugLogger` / `SymphonyDebugHUD` / `SymphonyStopWatch` | `Logger` / `HUD` / `StopWatch` |
| `SymphonyNotInitializedException` | `NotInitializedException` |
| `SymphonyAdministrator` / `SymphonyAssetProtector` / `SymphonyPackageLoader` | `Administrator` / `AssetProtector` / `PackageLoader` |
| `SymphonyDocumentation` / `SymphonyDocumentPageEnum` / `SymphonyMcpTools` | `Documentation` / `DocumentPageEnum` / `McpTools` |

#### Partitura / Attacca / Suite / Manuscript / Sonority / Fermata
| 6.x | 7.0.0 |
| --- | --- |
| `ServiceLocator.RegisterInstance` / `UnregisterInstance` / `DestroyInstance` / `IsExistInstance` | `Partitura.Register` / `Unregister` / `Destroy` / `IsRegistered` |
| `ServiceLocator.GetRequiredInstance<T>()` / `GetInstance<T>()` | `Partitura.Get<T>()` / `Partitura.TryGet<T>(out T)` |
| `ServiceInjector.Inject` / `CreateInstance` | `Partitura.Inject` / `CreateInstance` |
| `SymphonyLocateObject<T>` / `LocateTypeEnum.Singleton` / `.Locator` | `PartituraReference<T>` / `LifetimeEnum.Persistent` / `.Scene` |
| `SceneLoader.LoadSceneAsync` / `UnloadSceneAsync` / `IsExist` | `Attacca.LoadAsync` / `UnloadAsync` / `IsLoaded` |
| `SceneLoadRequest` / `LoadRequest` / `SceneLoadInfo` / `SceneInitializationException` | `Movimento` / `LoadInfo` / `InitializationException` |
| `SceneBlockAsset` / `SceneBlockLoader` / `BlockName` | `SuiteAsset` / `Attacca`（`SuiteAsset` 引数） / `SuiteName` |
| `SaveStore` / `SaveDataContent` / `SaveDataLoaderStrategy` | `Manuscript` / `Content` / `LoaderStrategy` |
| `AudioManager.VolumeSliderChanged` / `GetAudioSource` | `Sonority.SetVolume` / `TryGetSource`・`GetSource` |
| `PauseManager.Pause` / `OnPauseChanged` / `Pausable*` | `Fermata.SetPauseAll`・`IsPausedAny` / `AddPauseChangedHandler` / `NextFrameAsync` 等 |

#### 自動で移行されるもの
- `Assets/Resources/`、`Assets/Scripts/`、`Assets/Editor/`、`UserSettings/` 直下の旧 `SymphonyFrameWork` フォルダ（GUID 保持）
- 設定アセット、`Component`、`SuiteAsset`（旧 `Block Name` 読込）
- セーブデータ（キーは利用側型名のためそのまま読込可）
- ポーズカテゴリー生成物（`SymphonyFramework.Enum` へ統合）
:::

## 旧名の書き換えツール

メニュー `Tools > SymphonyFramework > Migrate 6.x Names` は、`Assets/` 以下のスクリプト（パッケージ除く）から 6.x の名前を探し、確認ダイアログ後に一括書き換えします（**実行前に必ずコミット**）。

- `using SymphonyFrameWork.X;` で取り込んだ型名・`SceneBlock*` → `Suite*`・同名型の `global::` 修飾を自動変換します。
- CI では `CommandLine.MigrateLegacyNames`（`-symphonyCheckOnly` 対応）が使えます（[コマンドラインからの実行](./EditorTools.md#コマンドラインからの実行)）。
- 転送用の旧名（`ServiceLocator` 等）は機械置換しないため、上のタブ例に沿って手で置き換えてください。

## 確かめ方

1. Console に `CS0618` 以外のエラーが無いこと。
2. Play Mode で登録・シーンロード・セーブ・ポーズが正常動作すること。
3. `CS0618` が 0 件になり、`SymphonyFramework.Obsolete` 参照を外してもコンパイルできること。

## 関連ドキュメント

- [非推奨 API と削除予定](./Deprecations.md)
- [EditorTools.md](./EditorTools.md)
- [CHANGELOG.md](../CHANGELOG.md)
