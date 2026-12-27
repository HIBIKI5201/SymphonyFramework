# Build Validation

UXML/USS の依存切れとフォント設定の不備を、手動実行・CI・プレイヤービルド前に検出する Editor 機能です。

## 解決する課題と Before / After

Unity Editor 上ではキャッシュで見えているのに、クリーン環境でビルドすると **「画面要素が欠ける」「日本語が豆腐（□）になる」「GUID がずれて USS が効かない」** といった事故が起きます。`Build Validation` はこれらを **ビルド前または CI で一括検知** して配布事故を防ぎます。

:::tabs
:::tab After（Build Validation）
- `Validate On Build` を有効化しておけば、不備をまとめて `BuildFailedException` で停止
- CI からは `CommandLine.ValidateBuild` で終了コード `1` として即座に検知
- 最初の 1 件で止めず、全件リストで一括修正できる
:::tab Before（手動目視・ビルド後発見）
- 実機・クリーンビルド後に初めて UI 破損や文字欠けに気づく
- `Clear Dynamic Data On Build` の設定漏れに気づきにくい
- 1 件直すたびに数分のビルドをやり直す羽目になる
:::

- **すること**: UXML/USS 参照の検査、TMP / UI Toolkit フォント設定の検査、全件一覧報告、不備時のビルド停止
- **しないこと**: 不備の自動修正、`Packages/` 内の検査、常時バックグラウンド監視

## 入口

| 操作 | 場所 |
| --- | --- |
| 設定 | `Project Settings > SymphonyFramework > Build Validation` |
| UXML 手動検証 | `Tools > SymphonyFramework > Build Validation > Validate UXML Dependencies` |
| フォント手動検証 | `Tools > SymphonyFramework > Build Validation > Validate Fonts` |
| CI 検証 | `SymphonyFramework.Editor.CommandLine.ValidateBuild`（[コマンドラインからの実行](../EditorTools.md#コマンドラインからの実行)） |

## 仕組みと検証ワークフロー

```mermaid
flowchart LR
  Step1["1. 手動検証で既存不備を洗い出し"] --> Step2["2. Roots / Required Characters 設定"]
  Step2 --> Step3["3. Validate On Build を ON にして共有"]
  Step3 --> CI["4. CI (CommandLine.ValidateBuild) & ビルド前検証"]
  CI -->|"不備あり"| Fail["全件一覧を出力しビルド停止 (exit 1)"]
  CI -->|"異常ゼロ"| Pass["プレイヤービルド続行"]
```

1. **ビルド前検証（`Validate On Build`）は既定で無効です。** パッケージ更新直後に既存プロジェクトのビルドが止まることはありません。
2. **最初の 1 件で止めず全件報告します。** ビルド時は `BuildFailedException` で 1 回にまとめて止めます。
3. **検索対象は `Assets/` 内だけです。**

## 機能一覧

| ID | 機能 | 入口 | 結果 |
| --- | --- | --- | --- |
| BV-01 | UXML/USS の手動検証 | `Tools > SymphonyFramework > Build Validation > Validate UXML Dependencies` | Console とダイアログへ出力 |
| BV-02 | フォントの手動検証 | `Tools > SymphonyFramework > Build Validation > Validate Fonts` | 同上 |
| BV-03 | ビルド前の検証 | 設定の `Validate On Build` | 不備があればビルド停止 |
| BV-04 | コマンドラインからの検証 | `CommandLine.ValidateBuild` | 不備ログを出し終了コード `1` |

## 実践レシピ

### プロジェクト導入時の推奨設定チェックリスト

1. `Project Settings > SymphonyFramework > Build Validation` を開く。
2. 最初は `Validate On Build` を OFF のまま、`Validate UXML Dependencies` と `Validate Fonts` を手動実行し、既存不備を洗い出す。
3. UI Toolkit のルート UXML を `UXML > Roots` に登録し、コードから `Q<T>("ElementName")` で引く要素名を `Required Element Names` に設定する。
4. 日本語等の文字化けを防ぐため、`Font > UI Toolkit Text Settings` と `Required Characters` を設定し、`Clear Dynamic Data On Build` の不備を解消する。
5. 全手動検証が通ったら `Validate On Build` を ON にし、`ProjectSettings/Packages/symphonyframework/BuildValidationConfig.asset` をコミットする。

## Editor機能

![Project Settings の Build Validation 設定画面](../Images/buildvalidation/settings.png)

:::details 全設定項目と検査ルール一覧
**設定保存先**: `ProjectSettings/Packages/symphonyframework/BuildValidationConfig.asset`（版管理に含める）

| UXML の項目 | 既定値 | 内容 |
| --- | --- | --- |
| `Validate On Build` | `false` | ビルド前検証の有効化 |
| `Force Reimport` | `false` | 依存先から同期再インポート（重いので通常 OFF） |
| `Roots` | 空 | 起点 UXML と必須要素名の組（空なら Assets 内全 UXML） |

| Font の項目 | 既定値 | 内容 |
| --- | --- | --- |
| `Validate On Build` | `false` | ビルド前検証の有効化 |
| `TextMesh Pro` | `true` | Assets 内最初の TMP Settings を検証 |
| `UI Toolkit` | `true` | Text Settings と全 Panel Settings の参照を検証 |
| `UI Toolkit Text Settings` | 未設定 | 共通参照すべき Text Settings |
| `Required Characters` | 空 | 既定フォントに必要な文字 |
| `Require Multi Atlas` | `false` | Dynamic フォントの Multi Atlas 要求 |

| 検証種別 | エラーになる主な状態 |
| --- | --- |
| UXML/USS | `src` 空・Assets 外・ファイル/meta 欠落・GUID 不一致・循環参照・インポートエラー・`CloneTree()` 後の要素名欠落 |
| フォント | Default Font 未設定・Dynamic の `Clear Dynamic Data On Build` 有効・Source Font 未設定・必須文字欠落・Panel Settings 参照不一致 |
:::

## 確かめ方

1. 手動検証を実行し、ダイアログと Console にエラーが出ないことを確認する。
2. 必要な方の `Validate On Build` を有効にする。
3. テスト用に必須要素名へ存在しない名前を入れてビルドが止まることを確認し、元へ戻す。

## 関連

- [Editor機能](../EditorTools.md)
- [ドキュメント索引](../index.md)
