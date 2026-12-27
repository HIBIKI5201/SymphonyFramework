# クイックスタート

Symphony Framework を Unity プロジェクトへ導入し、**シーン登録・サービス共有・非同期シーン遷移・BGM 再生・動作確認**までを約 15 分で動かす 0→1 チュートリアルです。

- **対応 Unity**: Unity 6（6000.0）以降
- **対象バージョン**: 7.11.2
- **到達ゴール**: `Title` から `Game` へ遷移し、スコアをシーン跨ぎで共有しながら BGM を鳴らせる最小構成

> [!TIP]
> コードを書かずに完成形を動かして体験したい場合は、[2D アクションサンプル解説（ActionGameSample）](./SamplesGuide.md) から始めるのもおすすめです。

## 1. パッケージをインストールする

Unity で `Window > Package Manager` を開き、左上の `+ > Install package from git URL...` に次の URL を入力します。

```text
https://github.com/HIBIKI5201/SymphonyFramework.git
```

バージョンを固定したい場合は、`Packages/manifest.json` へ `#v<バージョン>` 付きで記述します。

```json
{
  "dependencies": {
    "symphonyframework": "https://github.com/HIBIKI5201/SymphonyFramework.git#v7.11.2"
  }
}
```

> [!NOTE]
> 指定可能なバージョンは [タグの一覧](https://github.com/HIBIKI5201/SymphonyFramework/tags) で確認できます。依存パッケージ（Addressables / Input System / Newtonsoft Json 等）は UPM 導入時に自動解決されます。

## 2. 使う機能を有効にする（Setup ウィンドウ）

> [!IMPORTANT]
> **新しく導入したプロジェクトでは、全ての機能が無効の状態で始まります。** 導入後のコンパイルが終わると `Symphony Framework Setup` ウィンドウが自動で開きます。使う機能を ON にして `適用して閉じる` を押さない限り、各モジュールは初期化されず、呼び出すと `NotInitializedException` が発生します。

このチュートリアルでは、次の項目を ON にして **`適用して閉じる`** を押してください。

- **Runtime モジュール**: `Partitura`、`Attacca`、`Sonority`、`Debug HUD`（まとめて試す場合は `すべてON`）
- **Editor 機能**: `Auto Enum Generator`

後から変更したいときは `Window > SymphonyFramework > Setup` を開きます。

![Symphony Framework Setup ウィンドウ（全 Runtime モジュールと Editor 機能を有効化した状態）](./Images/quickstart/setup-window.png)

コンパイルが終わると、プロジェクト側へ設定アセットと自動生成コードが作成されます。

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

自前の Assembly Definition（`.asmdef`）を使う場合は、参照へ `SymphonyFramework` を追加してください。自動生成された `SceneListEnum` や `AudioGroupTypeEnum` を直接参照する場合だけ `SymphonyFramework.Enum` も追加します。

## 3. シーン登録と Enum 自動生成

1. 動作確認用のシーン `Title` と `Game` を作成します（`File > New Scene`）。
2. `File > Build Profiles`（または Build Settings）の Scene List に `Title` と `Game` を追加します。
3. 変更を保存すると、`AutoEnumGenerator` が自動で `Assets/Scripts/SymphonyFramework/SceneListEnum.cs` を再生成します。

```csharp
// 自動生成されるファイルのイメージ（手で編集しないでください）
namespace SymphonyFramework.Enum
{
    public enum SceneListEnum
    {
        Title = 0,
        Game = 1,
    }
}
```

> [!TIP]
> もし `SceneListEnum.cs` が更新されない場合は、`Window > SymphonyFramework > Symphony Administrator` の `Auto Enum Generator` パネルから手動生成を実行してください。

## 4. Partitura でサービスを共有する

`Partitura` は、Singleton や `FindObjectOfType` を使わずにシーンを跨いでインスタンスを共有する仕組みです。まずはスコアを保持する `ScoreService` を作成し、`Title` シーン（常駐させるオブジェクト）にアタッチします。

```csharp
using SymphonyFramework.PartituraModule;
using UnityEngine;

public sealed class ScoreService : MonoBehaviour
{
    public int Score { get; private set; }

    public void Add(int amount) => Score += amount;

    private void OnEnable()
    {
        Partitura.Register(this, LifetimeEnum.Scene);
    }

    private void OnDisable()
    {
        Partitura.Unregister(this);
    }
}
```

受け取り側は、次の 2 つの方法で取得できます。

:::tabs
:::tab Partitura.Get で取得する
```csharp
using SymphonyFramework.PartituraModule;
using UnityEngine;

public sealed class ScoreReader : MonoBehaviour
{
    private void Start()
    {
        ScoreService score = Partitura.Get<ScoreService>();
        score.Add(100);
        Debug.Log($"Score: {score.Score}");
    }
}
```
:::tab IInjectable で自動注入する
```csharp
using SymphonyFramework.PartituraModule;
using UnityEngine;

// シーンのルート GameObject に置くと、Attacca のロード完了前に自動で Inject が呼ばれます。
public sealed class ScoreBanner : MonoBehaviour, IInjectable<ScoreService>
{
    private ScoreService _score;

    public void Inject(ScoreService score) => _score = score;

    private void Start()
    {
        Debug.Log($"Injected Score: {_score.Score}");
    }
}
```
:::

> [!NOTE]
> `UnityEngine` と同名の `Component` を使う場合は `using PartituraComponent = SymphonyFramework.PartituraModule.Component;` のようにエイリアスで区別してください。

## 5. Attacca でシーンを非同期ロード・切替する

`Title` シーン上のオブジェクトへ次のスクリプトをアタッチします。`Movimento` は「シーン名と Active Scene 優先度」を表す値型です。

```csharp
using System;
using SymphonyFramework.AttaccaModule;
using SymphonyFramework.Enum;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class QuickStartEntry : MonoBehaviour
{
    public async void LoadGameAdditive()
    {
        Movimento movimento = new(nameof(SceneListEnum.Game), priority: 10);
        IProgress<float> progress = new Progress<float>(
            ratio => Debug.Log($"Loading: {ratio:P0}"));

        bool succeeded = await Attacca.LoadAsync(
            movimento,
            progress,
            mode: LoadSceneMode.Additive,
            token: destroyCancellationToken);

        if (succeeded)
        {
            Debug.Log("Game シーンのロードと初期化が完了しました。");
        }
    }

    public async void SwitchToGame()
    {
        // LoadFirst（既定）なら、Game のロード完了まで Title が動き続けます。
        await Attacca.CrossLoadAsync(
            nameof(SceneListEnum.Title),
            nameof(SceneListEnum.Game),
            CrossLoadOrderEnum.LoadFirst,
            token: destroyCancellationToken);
    }
}
```

> [!WARNING]
> `CrossLoadAsync` を呼ぶオブジェクトは、切り替えでアンロードされないシーンに配置してください。`LoadGameAdditive` のように `Title` を残す場合でも、`SceneManager.LoadScene` ではなく必ず `Attacca` を経由すると優先度管理・`IInjectable` 注入・`IInitializeAsync` 待機が働きます。

## 6. Sonority で BGM・SE を鳴らして音量を制御する

1. Unity で `AudioMixer` を作成し、`Master` 配下に `BGM` と `SE` グループを追加します。
2. 各グループの Volume を右クリックして `Expose 'Volume' to script` を選び、Exposed Parameters へ `BGMVolume`・`SEVolume` などの名前を付けます。
3. `Assets/Settings/SymphonyFramework/AudioConfig.asset` を開き、作成した `AudioMixer` と `Audio Group Setting List`（`Audio Group Name`・`Exposed Parameter Name`・`Is Loop`）を登録します。

```csharp
using SymphonyFramework.SonorityModule;
using UnityEngine;

public sealed class QuickStartAudio : MonoBehaviour
{
    [SerializeField] private AudioClip _bgmClip;

    private void Start()
    {
        if (Sonority.TryGetSource("BGM", out AudioSource bgm))
        {
            bgm.clip = _bgmClip;
            bgm.loop = true;
            bgm.Play();
            Sonority.SetVolume("BGM", 0.5f); // dB ではなく 0〜1 の比率
        }
    }
}
```

`AudioConfig.asset` を保存すると `AudioGroupTypeEnum` も更新されるため、本番実装では `nameof(AudioGroupTypeEnum.BGM)` のように指定してタイポを防げます。

## 7. Play Mode で動作を確認する

Play Mode を開始し、フレームワークの状態がリアルタイムに見えていることを確認しましょう。

1. `Window > SymphonyFramework > Symphony Administrator` を開きます。
2. `ランタイム` タブで各パネルを確認します。
   - **`Partitura` パネル**: `ScoreService` が登録済み一覧に表示される。
   - **`Attacca` パネル**: ロードした `Game` シーンが `Complete` になり、優先度に応じて Active になっている。
   - **`Sonority` パネル**: `BGM` グループと現在の音量（dB）が表示される。
3. Game View にフォーカスして **`Shift + D + P`** を押すと、Development Build 対応の **Debug HUD** が表示され、FPS・メモリ・登録テキストを確認できます。

![Play Mode 中の Symphony Administrator ランタイムタブ](./Images/editor/admin-runtime-tab.png)

## 次のステップ

:::cards
- [2D アクションサンプル解説](./SamplesGuide.md) — 全 Runtime モジュールを使った実ゲームの構成を 5 シーン単位で解剖
- [全体像・音楽用語マップ](./GlossaryAndArchitecture.md) — Partitura や Attacca などの音楽用語とゲームループ全体連携図
- [逆引きレシピ](./Recipes.md) — フェード遷移・ポーズ連携・セーブ暗号化など実践パターン集
- [Partitura](./Modules/Partitura.md) — サービス登録・コンストラクタ注入・Source Generator の詳細
- [Attacca](./Modules/Attacca.md) — Movimento / Stretto 切替と段階的ロードの詳細
:::
