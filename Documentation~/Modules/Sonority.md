# Sonority

AudioMixerのグループごとにAudioSourceを用意し、グループ単位で音量を変えます。名前は音楽の「響き」。音全体の鳴り方をまとめて整えるように、出力先ごとの再生元と音量を扱います。

## 目的と範囲

BGM・SEなどの出力先ごとに、再生用のAudioSourceと音量の操作口を1つずつ持てるようにします。

- **すること**: グループごとのAudioSourceの生成と保持（シーン遷移後も残る）、キーで指定した音の再生と停止、0〜1の比率による音量の変更、音を鳴らす仕組みの差し替え
- **しないこと**: クリップの読み込み、音量設定の保存、AudioMixerやグループの作成

## 入口

| 項目 | 内容 |
| --- | --- |
| namespace | `SymphonyFramework.SonorityModule` |
| 主な公開型 | `Sonority` / `SoundRequest` / `SoundHandle` / `IAudioOutputPort` |
| メニューパス | なし |
| 設定の保存先 | `Assets/Settings/SymphonyFramework/AudioConfig.asset`（7.5以前から使うプロジェクトでは `Assets/Resources/SymphonyFramework/`） |

## 仕組みの要点

1. **グループは`AudioConfig.asset`に書いた名前で引きます。** 名前はAudioMixer内のグループ名と一致させます。
2. **AudioSourceは、最初に`GetSource`、`TryGetSource`、`SetVolume`のどれかを呼んだ時点でまとめて作られます。** AudioMixerが未設定ならAudioSourceも、それを持つGameObjectも作られません。
3. **音量はAudioMixerの公開パラメーターへdBで書き込みます。** 利用側は0〜1の比率を渡し、dBへの変換はこのモジュールが行います。
4. **キーによる再生では、1グループで最大16音まで同時に鳴ります。** 上限を超えると、繰り返しではない最も古い音を止めて鳴らします。`GetSource`で取れるAudioSourceとは別のものを使うため、互いに影響しません。
5. **音を鳴らす仕組みは差し替えられます。** 標準はUnityのAudioSourceです。CRIWAREなどを使う場合は`IAudioOutputPort`を実装します。

## 使い分け

| 状況 | 選ぶAPI | 理由 |
| --- | --- | --- |
| 同時に何音も鳴らし、1音ずつ止めたい | `Sonority.Play(groupName, key)` / `TryPlay` | 再生ごとの`SoundHandle`で止められる。鳴らす仕組みを差し替えても呼び出し側は変わらない |
| AudioSourceを直接操作する再生 | `Sonority.GetSource(name)` | 設定漏れを `ArgumentException` で即座に検知できる |
| 任意の入力や省略可能グループ | `Sonority.TryGetSource(name, out source)` | null・空文字列・未登録でも例外を投げず `false` を返す |
| オプション画面のスライダー反映 | `Sonority.SetVolume(name, value)` | 0〜1の比率をAudioMixerの公開パラメーターへdB変換して設定できる |

## 機能一覧

| ID | 機能 | 使うAPI | 結果 |
| --- | --- | --- | --- |
| AUD-01 | AudioSourceの取得 | `Sonority.GetSource(name)` / `Sonority.TryGetSource(name, out source)` | 指定グループへ出力するAudioSourceを返す。未登録のとき、`GetSource`は`ArgumentException`、`TryGetSource`は`false` |
| AUD-02 | 音量の変更 | `Sonority.SetVolume(name, value)` | グループの公開パラメーターへ、比率から変換したdBを設定する |
| AUD-03 | キーによる再生 | `Sonority.Play(groupName, key)` / `Sonority.TryPlay(request, out handle)` | 音を鳴らし、`SoundHandle`を返す |
| AUD-04 | 停止と確認 | `Sonority.Stop(handle)` / `Sonority.IsPlaying(handle)` | 1つの再生だけを止める、再生中か調べる |
| AUD-05 | 音の登録 | `Sonority.RegisterClip(key, clip)` / `Sonority.UnregisterClip(key)` | キーとAudioClipを対応付ける |
| AUD-06 | 出力の差し替え | `Sonority.SetOutput(output)` | 以後の再生と音量変更を`IAudioOutputPort`の実装へ渡す |

`AudioConfig.asset`の項目は次のとおりです。

| 項目 | 内容 |
| --- | --- |
| Audio Mixer | 再生と音量制御に使うAudioMixer |
| Audio Group Setting List > Audio Group Name | AudioMixer内のグループ名 |
| Audio Group Setting List > Exposed Parameter Name | 音量変更に使う公開パラメーター名 |
| Audio Group Setting List > Is Loop | このグループのAudioSourceをループ再生にするか |

## クイックスタート

```csharp
using SymphonyFramework.SonorityModule;
using UnityEngine;

AudioSource bgm = Sonority.GetSource("BGM");
bgm.clip = bgmClip;
bgm.Play();

Sonority.SetVolume("BGM", 0.5f);

// 設定に無いかもしれないグループは TryGetSource で確かめる。
if (Sonority.TryGetSource("Voice", out AudioSource voice))
{
    voice.PlayOneShot(voiceClip);
}
```

## 実践レシピ

### AudioGroupTypeEnum と Slider UI を連携させる

グループ名を文字列で直接書くと綴り間違いが起きやすくなります。[AutoEnumGenerator](./AutoEnumGenerator.md) が `AudioConfig.asset` から生成する `AudioGroupTypeEnum` を使うと、再生とスライダー連動をコンパイル時に保護できます。音量値の永続化には [Manuscript](./Manuscript.md) を組み合わせます。

```csharp
using SymphonyFramework.Enum;
using SymphonyFramework.SonorityModule;
using UnityEngine;
using UnityEngine.UI;

public sealed class VolumeSliderPresenter : MonoBehaviour
{
    [SerializeField] private Slider _slider;
    [SerializeField] private AudioGroupTypeEnum _group;

    private void OnEnable()
    {
        _slider.onValueChanged.AddListener(HandleValueChanged);
    }

    private void OnDisable()
    {
        _slider.onValueChanged.RemoveListener(HandleValueChanged);
    }

    private void HandleValueChanged(float normalizedVolume)
    {
        Sonority.SetVolume(_group.ToString(), Mathf.Clamp01(normalizedVolume));
    }
}
```

### SEの一発再生とBGMの切り替え

グループごとに1つの `AudioSource` を永続保持するため、BGMは `clip` を差し替えて `Play()`、SEは `PlayOneShot` を使うとシーン遷移で音が途切れません。

```csharp
using SymphonyFramework.Enum;
using SymphonyFramework.SonorityModule;
using UnityEngine;

public sealed class SoundPlayer
{
    public void PlayBgm(AudioClip clip)
    {
        AudioSource bgm = Sonority.GetSource(nameof(AudioGroupTypeEnum.BGM));
        if (bgm.clip == clip && bgm.isPlaying) { return; }

        bgm.clip = clip;
        bgm.Play();
    }

    public void PlaySe(AudioClip clip, float volumeScale = 1.0f)
    {
        if (clip == null) { return; }

        AudioSource se = Sonority.GetSource(nameof(AudioGroupTypeEnum.SE));
        se.PlayOneShot(clip, volumeScale);
    }
}
```

### キーで鳴らして、1音ずつ止める

```csharp
using SymphonyFramework.SonorityModule;
using UnityEngine;

public sealed class ChargeSound : MonoBehaviour
{
    [SerializeField] private AudioClip _chargeClip;

    private SoundHandle _handle;

    private void Start()
    {
        Sonority.RegisterClip("Charge", _chargeClip);
    }

    public void Begin()
    {
        SoundRequest request = new("SE", "Charge", volume: 0.8f, isLoop: true);
        Sonority.TryPlay(request, out _handle);
    }

    public void End()
    {
        Sonority.Stop(_handle);
    }
}
```

登録したAudioClipは、Sonorityの終了まで保持されます。シーンごとに使う音は、要らなくなった時点で`UnregisterClip`を呼びます。

### 音を鳴らす仕組みを差し替える

`IAudioOutputPort`を実装し、最初の再生より前に`SetOutput`へ渡します。次の例は、鳴らした指定を記録するだけの出力です。テストでも同じ方法を使えます。

```csharp
using System.Collections.Generic;
using SymphonyFramework.SonorityModule;

public sealed class RecordingAudioOutput : IAudioOutputPort
{
    private readonly Dictionary<SoundHandle, SoundRequest> _playing = new();

    public bool TryPlay(SoundHandle handle, SoundRequest request)
    {
        _playing[handle] = request;
        return true;
    }

    public void Stop(SoundHandle handle) => _playing.Remove(handle);

    public bool IsPlaying(SoundHandle handle) => _playing.ContainsKey(handle);

    public void SetVolume(string groupName, float ratio) { }

    public void Release() => _playing.Clear();
}
```

```csharp
Sonority.SetOutput(new RecordingAudioOutput());
```

差し替えると、`GetSource`、`RegisterClip`、`UnregisterClip`は`NotSupportedException`を投げ、`TryGetSource`は`false`を返します。

## APIリファレンス

公開クラス: `SymphonyFramework.SonorityModule.Sonority`（`static class`）

| メソッド | 引数 | 戻り値 | 主な例外・動作 |
| --- | --- | --- | --- |
| `GetSource` | `string name` | `AudioSource` | 未初期化で `NotInitializedException`。`name` がnull/空または未登録で `ArgumentException` |
| `TryGetSource` | `string name, out AudioSource source` | `bool` | 未初期化で `NotInitializedException`。取得できない場合は `source = null` で `false` |
| `SetVolume` | `string name, float value` | `void` | 未初期化で `NotInitializedException`。`name` がnull/空で `ArgumentException`。`value` が `0.0f〜1.0f` 外で `ArgumentOutOfRangeException`。未登録グループは何もしない |
| `Play` | `string groupName, string key` | `SoundHandle` | グループかキーを解決できない場合は`ArgumentException` |
| `TryPlay` | `SoundRequest request, out SoundHandle handle` | `bool` | 鳴らせない場合は無効なハンドルで`false` |
| `Stop` | `SoundHandle handle` | `void` | 無効か、終わった再生では何もしない |
| `IsPlaying` | `SoundHandle handle` | `bool` | 無効か、終わった再生では`false` |
| `RegisterClip` | `string key, AudioClip clip` | `void` | 同じキーは置き換える。出力を差し替えている場合は`NotSupportedException` |
| `UnregisterClip` | `string key` | `bool` | 登録が無ければ`false`。再生中の音は止めない |
| `SetOutput` | `IAudioOutputPort output` | `void` | 前の出力を解放する。Play Modeへ入るたびに標準へ戻る |

`SoundRequest`（`readonly struct`）は`GroupName`、`Key`、`Volume`（0〜1）、`Pitch`（0より大きい）、`IsLoop`を持ちます。`SoundHandle`（`readonly struct`）は再生ごとの番号`Id`と`IsValid`を持ち、番号は再利用されません。

## うまくいかないとき

| 起きること | この機能の動き | 対処 |
| --- | --- | --- |
| AudioMixerが未設定 | 警告「オーディオミキサーがアサインされていません」を1回だけ出す。`GetSource`は`ArgumentException`、`TryGetSource`は`false` | `AudioConfig.asset`のAudio Mixerを設定する |
| グループ名がAudioMixerに無い | そのグループのAudioSourceを作らない | Audio Group Nameを、AudioMixer内のグループ名と一致させる |
| `AudioConfig.asset`に同じグループ名が2つある | 警告を出し、最初の設定だけを使う | 重複した項目を消す |
| 未登録のキーで再生した | `Play`は`ArgumentException`、`TryPlay`は警告を出して`false` | 先に`RegisterClip`でAudioClipを登録する |
| 未登録のグループ名を渡した | `GetSource`は`ArgumentException`、`TryGetSource`は`false`、`SetVolume`は何もしない | `AudioConfig.asset`へグループを足す |
| 公開パラメーターが見つからない | `SetVolume`が警告「<グループ名>のボリュームがありません」を出し、音量を変えない | AudioMixerで音量を公開し、その名前をExposed Parameter Nameへ書く |
| 名前が空、または比率が0〜1の外 | `ArgumentException`、`ArgumentOutOfRangeException`を投げる（`TryGetSource`の空の名前は`false`） | 呼び出し側の値を直す |
| 初期化前に呼んだ | `NotInitializedException`を投げる | 呼び出しを初期化後へ移す |

## 守ること

- `SetVolume`へ渡す値はdBではなく0〜1の比率にする。
- 設定に必ずあるグループは`GetSource`、無いかもしれないグループ（入力欄の値など）は`TryGetSource`で取る。
- グループ名の綴りの誤りを防ぐには、[AutoEnumGenerator](./AutoEnumGenerator.md)が生成する`AudioGroupTypeEnum`の`ToString()`を渡す。

## 確かめ方

- Play Modeで`GetSource`を呼び、例外にならないことと、`outputAudioMixerGroup`が目的のグループであることを確かめる。
- Console（または`Library/SymphonyFramework/Cache/Log.txt`）に、グループごとの「正常に追加されました」が出ていることを見る。

## 関連

- [AutoEnumGenerator](./AutoEnumGenerator.md)
- [Manuscript](./Manuscript.md)
- [Architecture.md](../Architecture.md)
- [Deprecations.md](../Deprecations.md)
- [CHANGELOG.md](../../CHANGELOG.md)
