# Build Validation

UXML/USSの依存切れとフォント設定の不備を、手動実行またはプレイヤービルド前に検出するEditor機能です。

## 目的と範囲

Editorでは見えているのに、クリーンな環境でビルドすると画面が欠けたり文字が消えたりする種類の不備を、ビルド前に見つけます。

- **すること**: UXML/USSの参照の検査、TextMesh ProとUI Toolkitのフォント設定の検査、不備の一覧表示、ビルド前検証で不備があればビルドを止める
- **しないこと**: 不備の自動修正、Packages内の設定の検査、常時の監視（実行するのは手動検証、コマンドライン、ビルド前だけ）

## 入口

| 操作 | 場所 |
| --- | --- |
| 設定 | `Project Settings > SymphonyFramework > Build Validation` |
| UXMLの手動検証 | `Tools > SymphonyFramework > Build Validation > Validate UXML Dependencies` |
| フォントの手動検証 | `Tools > SymphonyFramework > Build Validation > Validate Fonts` |
| CIからの検証 | `SymphonyFramework.Editor.CommandLine.ValidateBuild`（[コマンドラインからの実行](../EditorTools.md#コマンドラインからの実行)） |

## 仕組みの要点

1. **ビルド前の検証は、UXML・Fontとも既定で無効です。** 更新しただけで既存プロジェクトのビルドが止まらないようにするためです。
2. **不備は最初の1件で止めず、一覧で報告します。** ビルド時は有効な検証の結果をまとめ、不備があれば1回の`BuildFailedException`で止めます。
3. **検索するのは`Assets/`の中だけです。** 起点のUXMLと検証するText SettingsはAssets内に置きます。

## 機能一覧

| ID | 機能 | 入口 | 結果 |
| --- | --- | --- | --- |
| BV-01 | UXML/USSの手動検証 | `Tools > SymphonyFramework > Build Validation > Validate UXML Dependencies` | 結果をConsoleとダイアログへ出す |
| BV-02 | フォントの手動検証 | `Tools > SymphonyFramework > Build Validation > Validate Fonts` | 同上 |
| BV-03 | ビルド前の検証 | 設定の `Validate On Build` | 不備があればビルドを止める |
| BV-04 | コマンドラインからの検証 | `CommandLine.ValidateBuild` | 不備をログへ出し、終了コード1で終わる |

## Editor機能

### 設定

まず手動検証で結果を確認し、必要な方の `Validate On Build` を有効にしてください。
手動検証は `Validate On Build` の値にかかわらず実行され、結果をConsoleとダイアログへ表示します。

| UXMLの項目 | 既定値 | 内容 |
| --- | --- | --- |
| Validate On Build | false | ビルド前にUXMLを検証し、不備があればビルドを停止する |
| Force Reimport | false | 依存先からUXML/USSを同期再インポートする |
| Roots | 空 | 起点の `VisualTreeAsset` と必須要素名の組。空ならAssets内の全UXMLを起点にする |
| Roots > Asset | 未設定 | 検証するUXML。登録した行が未設定の場合はエラーにする |
| Roots > Required Element Names | 空 | 展開結果に必要な要素の `name`。空なら追加の必須名検査をしない |

| Fontの項目 | 既定値 | 内容 |
| --- | --- | --- |
| Validate On Build | false | ビルド前にフォントを検証し、不備があればビルドを停止する |
| TextMesh Pro | true | Assets内で最初に見つかったTMP Settingsを検証する |
| UI Toolkit | true | 指定したText Settingsと全Panel Settingsの参照を検証する |
| UI Toolkit Text Settings | 未設定 | 全Panel Settingsが共通で参照するText Settings |
| Required Characters | 空 | 既定フォントに必要な文字。空なら文字検査をしない |
| Require Multi Atlas | false | DynamicフォントにMulti Atlas Texturesを要求する |

設定は画面を開いたときに作成され、編集内容は自動で保存されます。画面を開き直したときと、表示中の再描画時に設定値を読み直します。

| 保存先 | 版管理 |
| --- | --- |
| `ProjectSettings/Packages/symphonyframework/BuildValidationConfig.asset` | 含める（プロジェクト共有） |

### UXML/USSの検証

起点から `Template` / `Style` の `src` を再帰的にたどります。`project://database/` のURIと、参照元からの相対パスに対応します。

| 検査 | エラーになる状態 |
| --- | --- |
| 参照文字列 | `src` が空、Assets外、UXML/USS以外への参照 |
| ソースとmeta | 参照先ファイルまたは `.meta` が無い |
| GUID | `src` に書かれたGUIDが参照先の実GUIDと一致しない |
| 循環 | 同じ依存経路で既に訪問中のアセットを再び参照する |
| インポート結果 | UXML/USSを読み込めない、またはインポートエラーがある |
| ソースの要素名 | `Template` を除くソース上の名前付き要素が `CloneTree()` 後に無い |
| 必須要素名 | Rootsで指定した名前が `CloneTree()` 後に無い |

`Force Reimport` は重い処理なので、通常は無効のまま使用できます。ソースや依存に不備を検出した枝では再インポートを控え、エラーを報告します。

### フォントの検証

| 検査 | エラーになる状態 |
| --- | --- |
| Text Settings | Default Font Assetが未設定、または既定フォントがDynamicなのにClear Dynamic Data On Buildが有効（Staticの既定フォントには作用しないため検査しない） |
| Dynamicフォント | フォント側のClear Dynamic Data On Buildが有効 |
| Multi Atlas | Require Multi Atlasが有効なのにMulti Atlas Texturesが無効 |
| 元フォント | DynamicフォントにSource Font Fileが設定されていない |
| ビルド依存 | 既定フォント、またはDynamicの元フォントがText Settingsの依存に含まれない |
| 必須文字 | Character Tableにも、DynamicのSource Font Fileにも文字が無い |
| Panel Settings | 共通のText Settingsを参照していない |
| シリアライズ項目 | 必要なプロパティが無い、または型が異なり検証できない |

TMP SettingsがAssets内に無い場合は、TMPの検査を省略した理由を結果へ残します。TMPのアセンブリへの参照追加は不要です。

UI Toolkit Text Settingsが未設定の場合は、全Panel Settingsが最初のPanel Settingsと同じ参照を持つかだけを検査します。この場合、既定フォントや必須文字の検査は行いません。

StaticフォントはCharacter Tableだけで必須文字を判定します。Dynamicでは元フォントから生成できる文字も認め、DynamicOSでは元フォントの設定とビルド依存の検査を適用しません。

Source Font Fileの文字検査は公開APIの `Font.HasCharacter(char)` を使用します。補助面の文字はCharacter Tableに保存されている場合に確認できます。

### 対象と結果

検索対象は `Assets/` に限り、Packages内の設定は列挙しません。起点のUXMLと検証するText SettingsはAssets内に置いてください。
Text SettingsがAssets外、または既定フォントがPackages内の場合は、その設定の検査を省略して理由を結果に残します。

XML構文エラーなどである起点の検査を続けられなくても、その理由を記録して他の起点を検証します。手動検証はビルドを開始しません。

## 実践レシピ

### プロジェクト導入時の推奨設定チェックリスト

1. `Project Settings > SymphonyFramework > Build Validation` を開く。
2. まず `Validate On Build` は無効のまま、`Tools > SymphonyFramework > Build Validation > Validate UXML Dependencies` と `Validate Fonts` を実行し、既存の不備を洗い出す。
3. UI Toolkit のルートUXMLを `UXML > Roots` に明示登録し、コードから `Q<T>("ElementName")` で引く要素名を `Required Element Names` に設定する。
4. 日本語など動的文字や固定文字がビルド後に豆腐化しないよう、`Font > UI Toolkit Text Settings` と `Required Characters` を埋めて `Clear Dynamic Data On Build` の設定不備を解消する。
5. すべての手動検査が通ったら、`Validate On Build` を有効化し、`ProjectSettings/Packages/symphonyframework/BuildValidationConfig.asset` をコミットしてCI・ローカル双方のビルドで破損を防ぐ。

## 確かめ方

1. 手動検証を実行し、ダイアログとConsoleにエラーが出なくなるまで直す。
2. 必要な方の `Validate On Build` を有効にする。
3. 意図的に不備を作った状態（例: 必須要素名に存在しない名前を入れる）でビルドし、止まることを確かめてから戻す。

## 関連

- [Editor機能](../EditorTools.md)
- [ドキュメント索引](../index.md)
