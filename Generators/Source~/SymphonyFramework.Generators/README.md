# SymphonyFramework.Generators

`Generators/SymphonyFramework.Generators.dll` の生成元です。`Source~` はUnityのインポート対象外で、Frameworkのアセンブリとは独立してビルドします。

## 生成するもの

`SymphonyFramework` を参照するアセンブリごとに、Partituraの注入を `InjectionRegistry` へ登録するコードを1ファイル生成します。登録された型では、注入時のリフレクションが要りません。

| 対象 | 条件 |
| --- | --- |
| `IInjectable<...>` の実装 | 抽象でも未確定ジェネリックでもないクラスで、`IInjectable<...>` が1種類だけ |
| `Partitura.CreateInstance<T>()` / `CreateInstance(typeof(T))` の `T` | 引数が最多のpublicコンストラクタが1つに決まる |

`private` や `protected` の入れ子の型など、生成コードから参照できないものは対象外です。実行時は従来のリフレクションで処理するため、動作は変わりません。

## 警告するもの

`ConstructorInjectionAnalyzer` が、`Partitura.CreateInstance` へ渡した型を調べます。必ず失敗すると言える場合だけ警告し、実行時の結果は変えません。

| ID | 条件 |
| --- | --- |
| `SYMPHONY0001` | 抽象型、interface、値型 |
| `SYMPHONY0002` | `public` なコンストラクタが無い |
| `SYMPHONY0003` | 引数が最多の `public` コンストラクタが2つ以上ある |
| `SYMPHONY0004` | 必須の引数をたどると循環する。`public` コンストラクタ1つだけで生成する具象クラスに限ってたどる |

依存が登録済みかは実行時まで決まらないため、調べません。

## ビルド

```bash
dotnet build -c Release
cp bin/Release/netstandard2.0/SymphonyFramework.Generators.dll ../../
```

ビルド後はUnityでDLLを再インポートし、EditModeとPlayModeのテストを実行してください。DLLの `.meta` は、`RoslynAnalyzer` ラベルと、全プラットフォーム無効の設定を保ちます。
