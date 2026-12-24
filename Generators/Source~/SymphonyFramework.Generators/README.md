# SymphonyFramework.Generators

`Generators/SymphonyFramework.Generators.dll` の生成元です。`Source~` はUnityのインポート対象外で、Frameworkのアセンブリとは独立してビルドします。

## 生成するもの

`SymphonyFramework` を参照するアセンブリごとに、Partituraの注入を `InjectionRegistry` へ登録するコードを1ファイル生成します。登録された型では、注入時のリフレクションが要りません。

| 対象 | 条件 |
| --- | --- |
| `IInjectable<...>` の実装 | 抽象でも未確定ジェネリックでもないクラスで、`IInjectable<...>` が1種類だけ |
| `Partitura.CreateInstance<T>()` / `CreateInstance(typeof(T))` の `T` | 引数が最多のpublicコンストラクタが1つに決まる |

`private` や `protected` の入れ子の型など、生成コードから参照できないものは対象外です。実行時は従来のリフレクションで処理するため、動作は変わりません。

## ビルド

```bash
dotnet build -c Release
cp bin/Release/netstandard2.0/SymphonyFramework.Generators.dll ../../
```

ビルド後はUnityでDLLを再インポートし、EditModeとPlayModeのテストを実行してください。DLLの `.meta` は、`RoslynAnalyzer` ラベルと、全プラットフォーム無効の設定を保ちます。
