using System;

namespace SymphonyFramework.FermataModule
{
    /// <summary>
    ///     既定カテゴリーと同じ意味として扱う、改名前のinterfaceへ付ける印。
    /// </summary>
    /// <remarks>
    ///     本体のアセンブリから旧名の転送を参照せずに、旧型を見分けるために使う。8.0.0 で転送と一緒に削除する。
    /// </remarks>
    [AttributeUsage(AttributeTargets.Interface, Inherited = false)]
    internal sealed class LegacyDefaultCategoryAttribute : global::System.Attribute
    {
    }
}
