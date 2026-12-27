# Sonority

AudioMixer のグループごとに AudioSource を用意し、キー指定の再生や 0〜1 比率での音量変更を行います。名前は音楽の「響き」に由来します。

## 解決する課題と Before / After

シーンごとに `AudioSource` が散らばると、遷移で音が途切れたり、音量スライダーの **リニア（0〜1）→ デシベル（dB）変換** を何度も書く羽目になります。`Sonority` はグループ単位の永続音源と音量操作口を 1 か所にまとめます。

:::tabs
:::tab After（Sonority）
```csharp
using SymphonyFramework.SonorityModule;
using UnityEngine;

if (Sonority.TryGetSource("BGM", out AudioSource bgm))
{
    bgm.clip = bgmClip;
    bgm.Play();
}
// dB 変換不要。0〜1 の比率を渡すだけ
Sonority.SetVolume("BGM", 0.5f);
```
:::tab Before（素の AudioMixer + AudioSource）
```csharp
float clamped = Mathf.Clamp(volume, 0.0001f, 1f);
float db = Mathf.Log10(clamped) * 20f;
mixer.SetFloat("BGMVolume", db);
// シーン遷移で DontDestroyOnLoad の AudioSource プールも自前管理
```
:::

- **すること**: グループごとの永続 AudioSource 生成・保持、キー指定再生（1 グループ最大 16 同時発音）と `SoundHandle` 停止、0〜1 比率の音量制御、`IAudioOutputPort` による出力差し替え
- **しないこと**: クリップのロード、音量設定の保存（[Manuscript](./Manuscript.md) を併用）、AudioMixer やグループの作成

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | `SymphonyFramework.SonorityModule` |
| 主な公開型 | `Sonority` / `SoundRequest` / `SoundHandle` / `IAudioOutputPort` |
| メニューパス | なし |
| 設定の保存先 | `Assets/Settings/SymphonyFramework/AudioConfig.asset`（7.5 以前は `Assets/Resources/SymphonyFramework/`） |

## クイックスタート

1. AudioMixer を作成し、`BGM`・`SE` グループを追加して Volume を Exposed Parameter として公開します。
2. `Assets/Settings/SymphonyFramework/AudioConfig.asset` に AudioMixer とグループ名・公開パラメーター名・`Is Loop` を登録します。
3. 次のコードで再生・音量変更を行います。

```csharp
using SymphonyFramework.SonorityModule;
using UnityEngine;

AudioSource bgm = Sonority.GetSource("BGM");
bgm.clip = bgmClip;
bgm.Play();

Sonority.SetVolume("BGM", 0.5f);

if (Sonority.TryGetSource("Voice", out AudioSource voice))
{
    voice.PlayOneShot(voiceClip);
}
```

## 仕組みとフロー

```mermaid
flowchart LR
  Mixer["AudioMixer (Groups / Exposed Params)"] --> Config["AudioConfig.asset"]
  Config --> Enum["AudioGroupTypeEnum (自動生成)"]
  Config --> Facade["Sonority (static)"]
  Facade --> Source["GetSource / TryGetSource (永続 AudioSource)"]
  Facade --> Key["Play / TryPlay (最大16音 / SoundHandle)"]
  Facade --> Vol["SetVolume (0〜1 → dB 変換)"]
  Facade -.-> Port["IAudioOutputPort (CRIWARE 等へ差替可)"]
```

1. **グループは `AudioConfig.asset` の名前で引きます**（AudioMixer 内のグループ名と一致させます）。
2. **AudioSource は初回アクセス時に生成されます。** AudioMixer 未設定なら生成されません。
3. **キー再生は `GetSource` と別プールです。** 1 グループ最大 16 音まで同時発音し、上限超過時は非ループの最古音を止めます。
4. **`IAudioOutputPort` で出力先を差し替えられます。** テスト時の記録用出力や外部ミドルウェア対応に使えます。

## 使い分け

| 状況 | 選ぶ API | 理由 |
| --- | --- | --- |
| 同時に何音も鳴らし、1 音ずつ止めたい | `Sonority.Play(groupName, key)` / `TryPlay` | `SoundHandle` で個別停止可能。出力差し替えにも強い |
| AudioSource を直接操作する | `Sonority.GetSource(name)` | 設定漏れを `ArgumentException` で即時検知 |
| 省略可能なグループや外部入力 | `Sonority.TryGetSource(name, out source)` | 例外を投げず `false` を返す |
| オプション画面のスライダー反映 | `Sonority.SetVolume(name, value)` | 0〜1 比率を自動で dB 変換して反映 |

## 実践レシピ

### `AudioGroupTypeEnum` と Slider UI を連携させる

```csharp
using SymphonyFramework.Enum;
using SymphonyFramework.SonorityModule;
using UnityEngine;
using UnityEngine.UI;

public sealed class VolumeSliderPresenter : MonoBehaviour
{
    [SerializeField] private Slider _slider;
    [SerializeField] private AudioGroupTypeEnum _group;

    private void OnEnable() => _slider.onValueChanged.AddListener(HandleValueChanged);
    private void OnDisable() => _slider.onValueChanged.RemoveListener(HandleValueChanged);

    private void HandleValueChanged(float normalizedVolume) =>
        Sonority.SetVolume(_group.ToString(), Mathf.Clamp01(normalizedVolume));
}
```

### キーで鳴らして 1 音ずつ止める（`SoundHandle`）

```csharp
using SymphonyFramework.SonorityModule;
using UnityEngine;

public sealed class ChargeSound : MonoBehaviour
{
    [SerializeField] private AudioClip _chargeClip;
    private SoundHandle _handle;

    private void Start() => Sonority.RegisterClip("Charge", _chargeClip);

    public void Begin()
    {
        SoundRequest request = new("SE", "Charge", volume: 0.8f, isLoop: true);
        Sonority.TryPlay(request, out _handle);
    }

    public void End() => Sonority.Stop(_handle);
}
```

### 出力を差し替える（`IAudioOutputPort`）

```csharp
using System.Collections.Generic;
using SymphonyFramework.SonorityModule;

public sealed class RecordingAudioOutput : IAudioOutputPort
{
    private readonly Dictionary<SoundHandle, SoundRequest> _playing = new();
    public bool TryPlay(SoundHandle handle, SoundRequest request) { _playing[handle] = request; return true; }
    public void Stop(SoundHandle handle) => _playing.Remove(handle);
    public bool IsPlaying(SoundHandle handle) => _playing.ContainsKey(handle);
    public void SetVolume(string groupName, float ratio) { }
    public void Release() => _playing.Clear();
}
// 最初の再生より前に Sonority.SetOutput(new RecordingAudioOutput());
```

## 機能一覧

| ID | 機能 | 使う API | 結果 |
| --- | --- | --- | --- |
| AUD-01 | AudioSource の取得 | `Sonority.GetSource` / `TryGetSource` | 指定グループへ出力する AudioSource を返す |
| AUD-02 | 音量の変更 | `Sonority.SetVolume(name, value)` | 比率から dB 変換し公開パラメーターへ設定 |
| AUD-03 | キーによる再生 | `Sonority.Play` / `TryPlay` | 音を鳴らし `SoundHandle` を返す |
| AUD-04 | 停止と確認 | `Sonority.Stop` / `IsPlaying` | 1 つの再生だけを停止・再生中確認 |
| AUD-05 | 音の登録 | `Sonority.RegisterClip` / `UnregisterClip` | キーと AudioClip を対応付ける |
| AUD-06 | 出力の差し替え | `Sonority.SetOutput(output)` | 以後の再生と音量変更を `IAudioOutputPort` へ渡す |

## APIリファレンス

:::details `Sonority`（static）メソッド・`AudioConfig.asset` 設定項目
| 項目（`AudioConfig.asset`） | 内容 |
| --- | --- |
| `Audio Mixer` | 再生と音量制御に使う AudioMixer |
| `Audio Group Setting List > Audio Group Name` | AudioMixer 内のグループ名 |
| `Audio Group Setting List > Exposed Parameter Name` | 音量変更に使う公開パラメーター名 |
| `Audio Group Setting List > Is Loop` | このグループの AudioSource をループ再生にするか |

| メソッド | 引数 | 戻り値 | 主な例外・動作 |
| --- | --- | --- | --- |
| `GetSource` | `string name` | `AudioSource` | 未登録・null/空で `ArgumentException` |
| `TryGetSource` | `string name, out AudioSource source` | `bool` | 取得不可時は `false` |
| `SetVolume` | `string name, float value` | `void` | `0.0f〜1.0f` 外で `ArgumentOutOfRangeException` |
| `Play` | `string groupName, string key` | `SoundHandle` | 解決不可時は `ArgumentException` |
| `TryPlay` | `SoundRequest request, out SoundHandle handle` | `bool` | 鳴らせない場合は `false` |
| `Stop` | `SoundHandle handle` | `void` | 無効・終了済みでは何もしない |
| `IsPlaying` | `SoundHandle handle` | `bool` | 無効・終了済みでは `false` |
| `RegisterClip` | `string key, AudioClip clip` | `void` | 出力差替時は `NotSupportedException` |
| `UnregisterClip` | `string key` | `bool` | 登録無しで `false`。再生中音は止めない |
| `SetOutput` | `IAudioOutputPort output` | `void` | 前の出力を解放。Play Mode ごとに標準へ戻る |

`SoundRequest`（`readonly struct`）は `GroupName`、`Key`、`Volume`、`Pitch`、`IsLoop`、`SoundHandle`（`readonly struct`）は `Id`、`IsValid` を持ちます。
:::

## うまくいかないとき

| 起きること | この機能の動き | 対処 |
| --- | --- | --- |
| AudioMixer が未設定 | 警告を 1 回出し、`GetSource` は例外、`TryGetSource` は `false` | `AudioConfig.asset` に AudioMixer を設定 |
| グループ名が AudioMixer に無い | AudioSource を作らない | `Audio Group Name` を一致させる |
| 未登録のキーで再生 | `Play` は `ArgumentException`、`TryPlay` は `false` | 先に `RegisterClip` で登録 |
| 公開パラメーターが無い | 警告を出し音量を変えない | Exposed Parameter 名を一致させる |
| 比率が 0〜1 外 | `ArgumentOutOfRangeException` | 0〜1 にクランプして渡す |
| 初期化前に呼んだ | `NotInitializedException` | Play 開始後の初期化後に呼ぶ |

## 守ること

- `SetVolume` へ渡す値は dB ではなく 0〜1 の比率にする。
- 必須グループは `GetSource`、省略可能グループは `TryGetSource` を使う。
- 綴りミス防止に [AutoEnumGenerator](./AutoEnumGenerator.md) の `AudioGroupTypeEnum` を使う。
- 出力を差し替えた場合、`GetSource` / `RegisterClip` / `UnregisterClip` は `NotSupportedException` になる。

## 確かめ方

- Play Mode 中に `Symphony Administrator > Sonority` パネルで登録グループと現在音量（dB）を確認する。
- Console（または `Log.txt`）にグループごとの「正常に追加されました」が出ていることを確認する。

## 関連

- [AutoEnumGenerator](./AutoEnumGenerator.md)
- [Manuscript](./Manuscript.md)
- [Architecture.md](../Architecture.md)
- [Deprecations.md](../Deprecations.md)
- [CHANGELOG.md](../../CHANGELOG.md)
