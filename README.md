# Symphony Framework

Symphony Frameworkは、Unityゲームで何度も作ることになる「シーン遷移」「サービス共有」「セーブ」「オーディオ」「ポーズ」を、同じ使い方で扱えるようにまとめたフレームワークです。

最初のシーンより前に自動で初期化されるため、専用のBootstrapシーンやManagerプレハブを用意せず、必要な機能から使い始められます。

- 対応Unity: **Unity 6（6000.0）以降**
- 現在のバージョン: **7.11.0**（6.x から上げる場合は [移行ガイド](./Documentation~/Migration7.md)）
- ドキュメント: **[Symphony Framework Documentation](https://hibiki5201.github.io/SymphonyFramework/)**（ローカル正本: [Documentation~/index.md](./Documentation~/index.md)）
- ライセンス: **MIT**

## インストール

Unityで `Window > Package Manager` を開き、`+ > Install package from git URL...` へ次のURLを入力します。

```text
https://github.com/HIBIKI5201/SymphonyFramework.git
```

バージョンを固定する場合は、URLの末尾へ `#v<バージョン>` を付けます。

```text
https://github.com/HIBIKI5201/SymphonyFramework.git#v7.10.1
```

指定できるバージョンは [タグの一覧](https://github.com/HIBIKI5201/SymphonyFramework/tags) で確認できます。

機能一覧、初期設定、各モジュールの使い方、サンプルの案内は [ドキュメント（GitHub Pages）](https://hibiki5201.github.io/SymphonyFramework/) を参照してください。

## リンク

- [ドキュメント（GitHub Pages）](https://hibiki5201.github.io/SymphonyFramework/)（`Ctrl+K` 検索・API仕様表・実践レシピ・解説動画導線つき）
- [変更履歴](./CHANGELOG.md)
- [開発用リポジトリ（SymphonyWorkspace）](https://github.com/HIBIKI5201/SymphonyWorkspace)

## ライセンス

Copyright (c) 2026 HIBIKI_5201

このプロジェクトはMIT Licenseで公開されています。詳細は [LICENSE.md](./LICENSE.md) を参照してください。
