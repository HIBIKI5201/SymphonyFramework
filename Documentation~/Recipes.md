# 逆引き実践レシピ集

複数のモジュールを組み合わせて実ゲームの要件を解く「そのまま貼って使える」レシピ集です。各モジュールの単体 API 仕様は `Modules/` 以下のリファレンスを参照してください。

> [!IMPORTANT]
> `SymphonyFramework.Utility`（`Awaitable` / `VisualElement`）、`SymphonyFramework.Debugger`（`Logger`）、`SymphonyFramework.PartituraModule`（`Component`）は、`UnityEngine` 等と同名の型を含みます。両方を `using` するファイルでは `using Awaitable = SymphonyFramework.Utility.Awaitable;` や `global::` 完全修飾で曖昧参照（`CS0104`）を防いでください。

## やりたいこと逆引き表

| やりたいこと | 組み合わせるモジュール | レシピ |
| --- | --- | --- |
| タイトル→ステージ→リザルトを暗転付きで 1 本の `async` にまとめたい | `Attacca` × `Suite` × `SymphonyTask` × `Tween` | [レシピ 1](#1-タイトルステージリザルトを暗転フェード付きで繋ぐ) |
| ポーズ中も UI と BGM だけ動かし、ゲームプレイと演出を止めたい | `Fermata` × `Sonority` × `Tween.PausableTweening` | [レシピ 2](#2-ポーズ中も-ui-と-bgm-を動かしゲームプレイだけ止める) |
| HUD シーンを閉じずにステージだけ切り替えたい | `Suite` × `Attacca.CrossLoadAsync` | [レシピ 3](#3-hud-シーンを残したままステージを切り替える) |
| ロード完了前に地形・データを非同期準備し、揃ってから暗転解除したい | `Attacca` `IInitializeAsync` × `Partitura` `IInjectable` | [レシピ 4](#4-非同期初期化と依存注入が終わるまで暗転を解かない) |
| 音量スライダーを型安全に繋ぎ、設定を永続化したい | `Sonority` × `AutoEnumGenerator` × `Manuscript` | [レシピ 5](#5-音量スライダーを型安全に繋いでセーブデータへ永続化する) |
| セーブをファイル保存にし、破損時にバックアップ復元を通知したい | `Manuscript`（`FileLoaderStrategy` / `LoadWithResultAsync`） | [レシピ 6](#6-ファイル保存へ切り替え破損時のバックアップ復元を通知する) |
| 暗号化やクラウド保存など独自の `LoaderStrategy` に差し替えたい | `Manuscript` × `Utility.Awaitable` | [レシピ 7](#7-独自の-loaderstrategy-で保存処理を差し替える) |
| 裏で次シーンを事前ロードし、ボタン押下と同時に切り替えたい | `Attacca` 段階切替（`Prepare`/`Enter`/`Complete`/`Cancel`） | [レシピ 8](#8-裏で次シーンを準備して合図で切り替える) |
| Development Build でシーン・サービス・ロード時間を監視したい | `Debug.HUD` × `StopWatch` × `Attacca` | [レシピ 9](#9-development-build-で保持シーンとロード時間を監視する) |
| CI や AI エージェントから状態 JSON と UXML/フォントを検証したい | `Debug.McpTools` × `BuildValidation` × `CommandLine` | [レシピ 10](#10-ci-や自動検証で状態とビルド品質を検査する) |

---

## 1. タイトル→ステージ→リザルトを暗転フェード付きで繋ぐ

常駐シーンの `Controller` にフローを 1 本の `SymphonyTask` で集約すると、遷移の順序・中断処理・並列保存が見通しよく書けます。

```csharp
using System.Threading;
using SymphonyFramework.AttaccaModule;
using SymphonyFramework.ManuscriptModule;
using SymphonyFramework.SuiteModule;
using SymphonyFramework.Utility;
using UnityEngine;

public sealed class GameFlowController : MonoBehaviour
{
    [SerializeField] private CanvasGroup _fadeCurtain;
    [SerializeField] private SuiteAsset[] _stages;

    private async void Start()
    {
        try
        {
            await RunLoopAsync(destroyCancellationToken);
        }
        catch (System.OperationCanceledException)
        {
            // Play Mode 終了やシーン破棄による正常な中断
        }
    }

    private async SymphonyTask RunLoopAsync(CancellationToken token)
    {
        while (true)
        {
            await Attacca.LoadAsync("Title", token: token);
            await FadeAsync(0f, 0.3f, token);

            // 開始入力やタイトル側の SymphonyTask を待機
            await UnityEngine.Awaitable.WaitForSecondsAsync(1.5f, token);

            await FadeAsync(1f, 0.3f, token);
            await Attacca.UnloadAsync("Title", token: token);

            foreach (SuiteAsset stage in _stages)
            {
                await Attacca.LoadAsync(stage, token: token);
                await FadeAsync(0f, 0.3f, token);
                await UnityEngine.Awaitable.WaitForSecondsAsync(3.0f, token);
                await FadeAsync(1f, 0.3f, token);
                await Attacca.UnloadAsync(stage, token: token);
            }

            // 保存が長引いても演出を待たせず、演出が先に終わっても保存を打ち切らない
            await SymphonyTask.WhenAll(
                SaveAsync(token),
                SymphonyTask.From(UnityEngine.Awaitable.WaitForSecondsAsync(1.0f, token)));
        }
    }

    private static async SymphonyTask SaveAsync(CancellationToken token) =>
        await Manuscript.SaveAsync<PlayerSaveData>(token);

    private async SymphonyTask FadeAsync(float target, float seconds, CancellationToken token)
    {
        await Tween.Tweening(
            _fadeCurtain.alpha,
            alpha => _fadeCurtain.alpha = alpha,
            target,
            seconds,
            token: token);
        _fadeCurtain.alpha = target;
    }
}
```

## 2. ポーズ中も UI と BGM を動かし、ゲームプレイだけ止める

`Time.timeScale = 0` に頼らず、`IPausable` を継承した空 interface で停止対象を分離します。

```csharp
using SymphonyFramework.FermataModule;
using SymphonyFramework.Utility;
using UnityEngine;

public interface IGameplayPausable : IPausable { }

public sealed class PauseToggle : MonoBehaviour
{
    public void TogglePause()
    {
        bool next = !Fermata.IsPaused<IGameplayPausable>();
        Fermata.SetPause<IGameplayPausable>(next);
    }
}

public sealed class CoinEffect : MonoBehaviour
{
    public async SymphonyTask PlayPopAsync()
    {
        Vector3 start = transform.position;
        // ポーズ中は演出が途中でピタッと止まり、解除後に続きから動く
        await Tween.PausableTweening<Vector3, IGameplayPausable>(
            start,
            pos => transform.position = pos,
            start + Vector3.up * 1.2f,
            0.25f,
            token: destroyCancellationToken);
    }
}
```

## 3. HUD シーンを残したままステージを切り替える

両方の `SuiteAsset` の `Entries` に共通の `Hud` シーンを含めて `Attacca.CrossLoadAsync` を呼ぶと、共通シーンは落とされず眠りもしません。

```csharp
using SymphonyFramework.AttaccaModule;
using SymphonyFramework.SuiteModule;
using UnityEngine;

public sealed class StageChanger : MonoBehaviour
{
    [SerializeField] private SuiteAsset _stage1;
    [SerializeField] private SuiteAsset _stage2;

    public async void MoveToStage2()
    {
        // Stage1 のみ保持しているシーンが落ち、共通の HUD は維持される
        bool ok = await Attacca.CrossLoadAsync(_stage1, _stage2, token: destroyCancellationToken);
        if (!ok) { Debug.LogWarning("ステージ切り替えに失敗しました。"); }
    }
}
```

> [!WARNING]
> `StageChanger` のような呼び出し元スクリプトは、切り替えで破棄されない常駐シーンに配置してください。

## 4. 非同期初期化と依存注入が終わるまで暗転を解かない

シーンのルート GameObject に `IInjectable` と `IInitializeAsync` を両方実装すると、`Attacca.LoadAsync` は「依存注入 → `InitializeAsync` 完了待機」まで終わってから戻ります。

```csharp
using System.Threading.Tasks;
using SymphonyFramework.AttaccaModule;
using SymphonyFramework.PartituraModule;
using UnityEngine;

public sealed class StageRoot : MonoBehaviour,
    IInjectable<PlayerSaveData>,
    IInitializeAsync
{
    private PlayerSaveData _save;

    Task IInitializeAsync.InitializeTask { get; set; }

    public void Inject(PlayerSaveData save) => _save = save;

    async Task IInitializeAsync.InitializeAsync()
    {
        // 地形生成やテーブル読込をフレーム分散して実行
        await Task.Yield();
    }
}
```

## 5. 音量スライダーを型安全に繋いでセーブデータへ永続化する

`AudioConfig.asset` のグループ名から生成された `AudioGroupTypeEnum` を使うと、文字列のタイポをコンパイル時に防げます。

```csharp
using System;
using SymphonyFramework.Enum;
using SymphonyFramework.ManuscriptModule;
using SymphonyFramework.SonorityModule;
using UnityEngine;
using UnityEngine.UI;

[Serializable]
public sealed class AudioSettingsData : Content
{
    public float BgmVolume = 0.7f;
    public float SeVolume = 0.8f;
}

public sealed class AudioOptionView : MonoBehaviour
{
    [SerializeField] private Slider _bgmSlider;
    [SerializeField] private AudioGroupTypeEnum _bgmGroup = AudioGroupTypeEnum.BGM;

    private AudioSettingsData _data;

    private async void Start()
    {
        _data = await Manuscript.LoadAsync<AudioSettingsData>(destroyCancellationToken);
        _bgmSlider.SetValueWithoutNotify(_data.BgmVolume);
        Sonority.SetVolume(_bgmGroup.ToString(), _data.BgmVolume);
        _bgmSlider.onValueChanged.AddListener(OnBgmChanged);
    }

    private void OnDestroy() => _bgmSlider.onValueChanged.RemoveListener(OnBgmChanged);

    private void OnBgmChanged(float value)
    {
        _data.BgmVolume = Mathf.Clamp01(value);
        Sonority.SetVolume(_bgmGroup.ToString(), _data.BgmVolume);
    }

    public async void SaveAndClose() =>
        await Manuscript.SaveAsync<AudioSettingsData>(destroyCancellationToken);
}
```

## 6. ファイル保存へ切り替え、破損時のバックアップ復元を通知する

`Project Settings > SymphonyFramework > Manuscript` の `Loader` で `JsonUtilityFileLoaderStrategy` または `NewtonsoftFileLoaderStrategy` を選ぶと、コード変更なしで一時ファイル書き換え＆`.bak` バックアップ方式になります。

```csharp
using SymphonyFramework.ManuscriptModule;
using UnityEngine;

public sealed class SaveLoaderWithNotice : MonoBehaviour
{
    public async void LoadPlayer()
    {
        LoadResult<PlayerSaveData> result =
            await Manuscript.LoadWithResultAsync<PlayerSaveData>(destroyCancellationToken);

        switch (result.Status)
        {
            case LoadStatusEnum.RecoveredFromBackup:
                Debug.LogWarning("破損を検知したため、1 つ前のバックアップから復元しました。");
                break;
            case LoadStatusEnum.Corrupted:
                Debug.LogWarning("セーブデータが読めないため、初期状態で開始します。");
                break;
        }
    }
}
```

## 7. 独自の `LoaderStrategy` で保存処理を差し替える

`[Serializable]` を付けて `FileLoaderStrategy` または `LoaderStrategy` を継承すると、Project Settings の `Loader` ドロップダウンへ自動で並びます。

```csharp
using System;
using System.IO;
using SymphonyFramework.ManuscriptModule;
using UnityEngine;

[Serializable]
public sealed class CustomFolderFileLoader : FileLoaderStrategy
{
    protected override string ResolveDirectoryPath() =>
        Path.Combine(Application.persistentDataPath, "MyGameSaves");

    protected override string SerializeToJson(Type dataType, Content data) =>
        JsonUtility.ToJson(data);

    protected override void OverwriteFromJson(Type dataType, string json, Content data) =>
        JsonUtility.FromJsonOverwrite(json, data);
}
```

> [!TIP]
> 同期で終わる独自 `LoaderStrategy` を書くときは、`null` ではなく `SymphonyFramework.Utility.Awaitable.Completed()` や `FromResult(json)` を返してください。

## 8. 裏で次シーンを準備して、合図で切り替える

ロード待ちを感じさせたくないタイトル→本編遷移では、`PrepareCrossLoadAsync` で裏ロードしておき、ボタン押下時に `Enter` → `Complete` を呼びます。

```csharp
using SymphonyFramework.AttaccaModule;
using UnityEngine;

public sealed class PreloadTransition : MonoBehaviour
{
    [SerializeField] private CanvasGroup _curtain;
    private bool _isReady;

    private async void Start()
    {
        Stretto stretto = new(new Movimento("Title"), new Movimento("Game"), CrossLoadOrderEnum.LoadFirst);
        _isReady = await Attacca.PrepareCrossLoadAsync(stretto, token: destroyCancellationToken);
    }

    public async void OnStartClick()
    {
        if (!_isReady) { return; }
        _isReady = false;

        _curtain.alpha = 1f;
        await Attacca.EnterCrossLoadAsync();    // Title を眠らせ、Game を起こして初期化
        _curtain.alpha = 0f;
        await Attacca.CompleteCrossLoadAsync(); // Title をアンロード
    }
}
```

## 9. Development Build で保持シーンとロード時間を監視する

`HUD.AddText` と `StopWatch` はリリースビルドから自動で取り除かれるため、デバッグ計測を本番コードと同じ場所に安心して置けます。

```csharp
using System.Linq;
using SymphonyFramework.AttaccaModule;
using SymphonyFramework.Debugger;
using UnityEngine;

public sealed class RuntimeMonitor : MonoBehaviour
{
    private void OnEnable() => HUD.AddText(FormatStatus);
    private void OnDisable() => HUD.RemoveText(FormatStatus);

    public async void LoadWithTiming(string sceneName)
    {
        StopWatch.Start($"Load:{sceneName}");
        await Attacca.LoadAsync(sceneName, token: destroyCancellationToken);
        StopWatch.Stop($"Load:{sceneName}");
    }

    private static string FormatStatus() =>
        "Scenes: " + string.Join(", ", Attacca.GetSceneInfos().Select(info => $"{info.SceneName}({info.State})"));
}
```

## 10. CI や自動検証で状態とビルド品質を検査する

GUI を開かずに状態 JSON を取得したい場合は `McpTools`、CI から UXML/USS 依存とフォント設定を検証したい場合は `CommandLine.ValidateBuild` を使います。

```bash
Unity -batchmode -projectPath . -quit -logFile - \
  -executeMethod SymphonyFramework.Editor.CommandLine.ValidateBuild \
  -symphonyValidations uxml,fonts
```

```csharp
#if UNITY_EDITOR
using SymphonyFramework.Editor.Debugger;

public static class SnapshotCheck
{
    public static void LogRuntimeState()
    {
        UnityEngine.Debug.Log(McpTools.GetAttaccaJson());
        UnityEngine.Debug.Log(McpTools.GetPartituraJson());
    }
}
#endif
```

## 関連ドキュメント

- [2D アクションサンプル解説](./SamplesGuide.md) — 上記レシピの実動版（`ActionGameSample`）
- [全体像・音楽用語マップ](./GlossaryAndArchitecture.md) — モジュール全体の連携図
- [Modules/](./Modules/Partitura.md) — 各モジュールの API リファレンス
