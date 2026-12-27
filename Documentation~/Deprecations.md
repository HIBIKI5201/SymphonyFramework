# 非推奨APIと削除予定

`[Obsolete]` を付けた公開 API と、その削除予定の一覧です。**「今なお非推奨で、まだ消えていないもの」の正本**として扱います（時系列履歴は [CHANGELOG.md](../CHANGELOG.md)）。

> [!WARNING]
> **下記の転送用旧 API と `SymphonyFramework.Obsolete` アセンブリは 8.0.0 で削除予定です。** 早めに移行先の現行 API へ書き換えてください。

---

## 削除予定の一覧

### 7.11.0（Editor 用定数・Utility の改名）

| 対象 | 移行先 | 非推奨にした版 | 削除予定 | 備考 |
| --- | --- | --- | --- | --- |
| `Constant.TOOL_MENU_PATH` / `TOOL_MENU_SETTING_PATH` / `WINDOW_MENU_PATH` | `EditorConstant` 同名定数 | 7.11.0 | 8.0.0 | Editor 専用へ移動 |
| `Constant.GetFrameworkAbsolutePath()` | `EditorConstant.GetFrameworkAbsolutePath()` | 7.11.0 | 8.0.0 | 同上 |
| `EditorConstant.IsPackage(string)` | `EditorConstant.IsPackage()` | 7.11.0 | 8.0.0 | Package Manager 情報で判定 |
| `EditorConstant.PROJCET_SETTING_FILE_PATH` | `EditorConstant.PROJECT_SETTING_FILE_PATH` | 7.11.0 | 8.0.0 | 綴り修正 |
| `Utility.Awaitable.BackGroundThreadAction` | `Awaitable.BackgroundThreadActionAsync` | 7.11.0 | 8.0.0 | [Utility](./Modules/Utility.md) 参照 |
| `Utility.Awaitable.BackGroundThreadActionAsync` | `Awaitable.BackgroundThreadActionAsync` | 7.11.0 | 8.0.0 | 綴り統一 |

### 7.10.0（Suite の Attacca への統合・`LoadRequest` 廃止）

```csharp
// Before（7.9 まで / 非推奨）
// await Attacca.LoadAsync(new LoadRequest("Game", priority: 10));
// await Suite.LoadAsync(stageAsset);

// After（7.10+ / 推奨）
await Attacca.LoadAsync(new Movimento("Game", priority: 10));
await Attacca.LoadAsync(stageAsset);
```

| 対象 | 移行先（直リンク） | 非推奨にした版 | 削除予定 |
| --- | --- | --- | --- |
| `SuiteModule.Suite.LoadAsync` / `UnloadAsync` | [`Attacca.LoadAsync(SuiteAsset)` / `UnloadAsync`](./Modules/Suite.md) | 7.10.0 | 8.0.0 |
| `SuiteModule.Suite.IsLoaded(string)` | [`Attacca.IsLoaded(SuiteAsset)` / `TryGetSuiteInfo`](./Modules/Suite.md) | 7.10.0 | 8.0.0 |
| `SuiteModule.Suite.TryGetInfo` / `GetInfos` | [`Attacca.TryGetSuiteInfo` / `GetSuiteInfos`](./Modules/Suite.md) | 7.10.0 | 8.0.0 |
| `AttaccaModule.LoadRequest`（および受付 2 件） | [`Movimento`](./Modules/Attacca.md) | 7.10.0 | 8.0.0 |

### 7.0.0（6.x の名前からの転送・`SymphonyFramework.Obsolete`）

移行手順と Before/After コード比較は [Migration7.md](./Migration7.md) にまとめています。

| 対象（`SymphonyFrameWork.*`） | 移行先（直リンク） | 非推奨にした版 | 削除予定 |
| --- | --- | --- | --- |
| `System.ServiceLocate.ServiceLocator` / `ServiceInjector` | [`Partitura`](./Modules/Partitura.md) | 7.0.0 | 8.0.0 |
| `System.ServiceLocate.SymphonyLocateObject<T>` | [`PartituraReference<T>`](./Modules/Partitura.md) | 7.0.0 | 8.0.0 |
| `System.ServiceLocate.IInjectable` / `LocateTypeEnum` | [`PartituraModule.IInjectable` / `LifetimeEnum`](./Modules/Partitura.md) | 7.0.0 | 8.0.0 |
| `System.SceneLoad.SceneLoader` | [`Attacca`](./Modules/Attacca.md) | 7.0.0 | 8.0.0 |
| `System.SceneBlock.SceneBlockLoader` | [`Attacca`（`SuiteAsset` 引数）](./Modules/Suite.md) | 7.0.0 | 8.0.0 |
| `System.SaveSystem.SaveStore` / `SaveDataContent` / `SaveDataLoaderStrategy` | [`Manuscript` / `Content` / `LoaderStrategy`](./Modules/Manuscript.md) | 7.0.0 | 8.0.0 |
| `System.AudioManager` | [`Sonority`](./Modules/Sonority.md) | 7.0.0 | 8.0.0 |
| `System.PauseManager`（入れ子 `IPausable` 含む） | [`Fermata` / `IPausable`](./Modules/Fermata.md) | 7.0.0 | 8.0.0 |
| 6.x 名前空間ごとの目印（internal） | `using` 行の更新のみ | 7.0.0 | 8.0.0 |

> [!NOTE]
> `LoadRequest` と 6.x 名前空間の目印だけは `SymphonyFramework` 本体に残っており、他は `SymphonyFramework.Obsolete` アセンブリに分離されています。

---

## 削除の方針

- `[Obsolete]`（`error: false`）を付けたら、同じ変更でこの文書と CHANGELOG の `### Deprecated` へ追記する。
- **削除は必ずメジャー更新で行う。** 削除後は[削除済み](#削除済み)へ移す。

---

## 削除済み

:::details 6.20.0（7.0.0 命名整理 Round 5）で削除完了した項目
| 対象 | 移行先 | 備考 |
| --- | --- | --- |
| `SymphonyDebugLogger.DirectLog` / `TextLog` | `Logger.LogDirect` / `LogText` | |
| `SymphonyDebugLogger.CheckComponentNull` / `IsComponentNotNull` | `Logger.LogAndCheckComponentNull` | 戻り値の意味に注意 |
| `SymphonyTween.TweeningLerp` / `TweeningCurve` | `Tween.Tweening` | `Awaitable` を返す |
| `EditorSymphonyConstant.ASSET_STORE_TOOLS_IGNORE_FILE` | `EditorConstant.ASSET_STORE_TOOLS_CONFIG_FILE_NAME` | `ignore.txt` 移行削除 |
| `AssetStoreToolsPackager.PackageModeEnum` / `Export(..., PackageModeEnum, ...)` | `AssetStoreToolsPackagePipeline` | |
| `AssetStoreToolsPackageContext` | `AssetStoreToolsPackageExportContext` | |
| `PauseManager.Pause` / `OnPauseChanged` | `Fermata.SetPauseAll`・`IsPausedAny` / `AddPauseChangedHandler` | |
| カテゴリーなし `PauseManager.Pausable*` 6 件 | `Fermata.NextFrameAsync` / `WaitForSeconds*` / `WaitUntilAsync` / `DestroyAsync` / `InvokeAsync` | 全カテゴリー対象として正式化 |
:::

---

## 関連ドキュメント

- [CHANGELOG.md](../CHANGELOG.md)
- [Migration7.md](./Migration7.md)
- [トップページ](./index.md)
- [AgentUsage.md](./AgentUsage.md)
