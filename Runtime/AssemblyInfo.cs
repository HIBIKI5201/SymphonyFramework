using System.Runtime.CompilerServices;

// Editor機能が設定アセットと内部実装を共有できるよう、配布アセンブリ内に可視性を限定して公開する。
[assembly: InternalsVisibleTo("SymphonyFramework.Editor")]

// 旧名の転送だけを持つアセンブリが、改名後の実装へ処理を渡せるようにする。8.0.0 で削除する。
[assembly: InternalsVisibleTo("SymphonyFramework.Obsolete")]

// テストアセンブリはパッケージ同梱（Tests/）であり、UNITY_INCLUDE_TESTS が
// 定義された環境でのみコンパイルされる。内部実装の単体テストのために公開する。
[assembly: InternalsVisibleTo("SymphonyFramework.Tests.Editor")]
[assembly: InternalsVisibleTo("SymphonyFramework.Tests.Runtime")]
