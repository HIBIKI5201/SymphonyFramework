using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace SymphonyFramework.Generators
{
    /// <summary>
    ///     Partituraの注入をリフレクションなしで行うための登録コードを生成する。
    /// </summary>
    /// <remarks>
    ///     生成できない型には何も出力しない。実行時は登録の無い型をリフレクションで処理するため、
    ///     **判断に迷う型は必ず対象から外す。** 誤ったコードを出すと利用側のコンパイルが壊れる。
    /// </remarks>
    [Generator]
    public sealed class InjectionRegistrationGenerator : IIncrementalGenerator
    {
        private const string PARTITURA_NAMESPACE = "SymphonyFramework.PartituraModule";
        private const string PARTITURA_NAME = "Partitura";
        private const string INJECTABLE_NAME = "IInjectable";
        private const string CREATE_INSTANCE_NAME = "CreateInstance";
        private const string REGISTRY_METADATA_NAME = PARTITURA_NAMESPACE + ".InjectionRegistry";
        private const string INITIALIZE_ATTRIBUTE_METADATA_NAME = "UnityEngine.RuntimeInitializeOnLoadMethodAttribute";
        private const string REGISTRY = "global::" + REGISTRY_METADATA_NAME;

        /// <summary>
        ///     注入の対象を集め、アセンブリごとに1ファイルの登録コードを出力する。
        /// </summary>
        /// <param name="context"> Generatorの初期化コンテキスト。 </param>
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            // 途中の値を文字列だけにし、無関係な編集では後段を動かさない。
            IncrementalValuesProvider<string> injectors = context.SyntaxProvider
                .CreateSyntaxProvider(
                    static (node, _) => node is ClassDeclarationSyntax { BaseList: not null }
                        or RecordDeclarationSyntax { BaseList: not null },
                    static (syntaxContext, token) => CreateInjectorStatement(syntaxContext, token))
                .Where(static statement => statement != null)
                .Select(static (statement, _) => statement!);

            IncrementalValuesProvider<string> factories = context.SyntaxProvider
                .CreateSyntaxProvider(
                    static (node, _) => IsCreateInstanceCandidate(node),
                    static (syntaxContext, token) => CreateFactoryStatement(syntaxContext, token))
                .Where(static statement => statement != null)
                .Select(static (statement, _) => statement!);

            // Unityは参照するすべてのアセンブリでGeneratorを動かすため、登録先が見えるかを確かめる。
            IncrementalValueProvider<bool> isSupported = context.CompilationProvider.Select(
                static (compilation, _) =>
                    compilation.GetTypeByMetadataName(REGISTRY_METADATA_NAME) != null
                    && compilation.GetTypeByMetadataName(INITIALIZE_ATTRIBUTE_METADATA_NAME) != null);

            context.RegisterSourceOutput(
                injectors.Collect().Combine(factories.Collect()).Combine(isSupported),
                static (productionContext, input) =>
                {
                    if (!input.Right) { return; }

                    Emit(productionContext, input.Left.Left, input.Left.Right);
                });
        }

        /// <summary>
        ///     クラス宣言から、注入処理を登録する文を作る。
        /// </summary>
        /// <returns> 登録する文。対象にできない場合はnull。 </returns>
        private static string? CreateInjectorStatement(GeneratorSyntaxContext context, CancellationToken token)
        {
            if (context.SemanticModel.GetDeclaredSymbol(context.Node, token) is not INamedTypeSymbol type) { return null; }

            if (type.IsAbstract || type.IsStatic || ContainsTypeParameter(type)) { return null; }

            INamedTypeSymbol[] contracts = type.AllInterfaces
                .Where(IsInjectableContract)
                .ToArray();

            // 複数ある場合にどれを使うかは実行時の列挙順で決まるため、同じ結果を保証できない。
            if (contracts.Length != 1) { return null; }

            INamedTypeSymbol contract = contracts[0];
            Compilation compilation = context.SemanticModel.Compilation;
            if (!CanReference(type, compilation)
                || !contract.TypeArguments.All(argument => CanReference(argument, compilation)))
            {
                return null;
            }

            string arguments = string.Join(", ", contract.TypeArguments.Select(GetName));
            string partitura = $"global::{PARTITURA_NAMESPACE}.{PARTITURA_NAME}";
            return $"{REGISTRY}.RegisterInjector(typeof({GetName(type)}), static target => "
                + $"{partitura}.Inject<{arguments}>(({GetName(contract)})target));";
        }

        /// <summary>
        ///     構文だけで、CreateInstanceの呼び出しらしいものを絞り込む。
        /// </summary>
        private static bool IsCreateInstanceCandidate(SyntaxNode node)
        {
            if (node is not InvocationExpressionSyntax invocation) { return false; }

            SimpleNameSyntax? name = invocation.Expression switch
            {
                MemberAccessExpressionSyntax access => access.Name,
                SimpleNameSyntax simpleName => simpleName,
                _ => null,
            };
            return name?.Identifier.ValueText == CREATE_INSTANCE_NAME;
        }

        /// <summary>
        ///     CreateInstanceの呼び出しから、生成処理を登録する文を作る。
        /// </summary>
        /// <returns> 登録する文。対象にできない場合はnull。 </returns>
        private static string? CreateFactoryStatement(GeneratorSyntaxContext context, CancellationToken token)
        {
            InvocationExpressionSyntax invocation = (InvocationExpressionSyntax)context.Node;
            if (context.SemanticModel.GetSymbolInfo(invocation, token).Symbol is not IMethodSymbol method
                || method.ContainingType.Name != PARTITURA_NAME
                || method.ContainingNamespace.ToDisplayString() != PARTITURA_NAMESPACE)
            {
                return null;
            }

            ITypeSymbol? created = null;
            if (method.TypeArguments.Length == 1) { created = method.TypeArguments[0]; }
            else if (invocation.ArgumentList.Arguments.Count == 1
                && invocation.ArgumentList.Arguments[0].Expression is TypeOfExpressionSyntax typeOf)
            {
                created = context.SemanticModel.GetTypeInfo(typeOf.Type, token).Type;
            }

            Compilation compilation = context.SemanticModel.Compilation;
            if (created is not INamedTypeSymbol { TypeKind: TypeKind.Class, IsAbstract: false, IsUnboundGenericType: false } type
                || ContainsTypeParameter(type)
                || !CanReference(type, compilation))
            {
                return null;
            }

            // 実行時のConstructionPlannerと同じ規則で選ぶ。決められない場合の例外も実行時に任せる。
            IMethodSymbol[] constructors = type.InstanceConstructors
                .Where(constructor => constructor.DeclaredAccessibility == Accessibility.Public)
                .ToArray();
            if (constructors.Length == 0) { return null; }

            int maxCount = constructors.Max(constructor => constructor.Parameters.Length);
            IMethodSymbol[] selected = constructors
                .Where(constructor => constructor.Parameters.Length == maxCount)
                .ToArray();
            if (selected.Length != 1 || IsObsoleteError(selected[0])) { return null; }

            List<string> arguments = new();
            foreach (IParameterSymbol parameter in selected[0].Parameters)
            {
                string? argument = CreateArgument(parameter, compilation);
                if (argument == null) { return null; }

                arguments.Add(argument);
            }

            return $"{REGISTRY}.RegisterFactory(typeof({GetName(type)}), static () => "
                + $"new {GetName(type)}({string.Join(", ", arguments)}));";
        }

        /// <summary>
        ///     コンストラクタ引数1件を解決する式を作る。
        /// </summary>
        /// <returns> 式。正しく書き表せない引数の場合はnull。 </returns>
        private static string? CreateArgument(IParameterSymbol parameter, Compilation compilation)
        {
            if (parameter.RefKind != RefKind.None || !CanReference(parameter.Type, compilation)) { return null; }

            string type = GetName(parameter.Type);
            if (!parameter.HasExplicitDefaultValue) { return $"{REGISTRY}.Resolve<{type}>()"; }

            object? value = parameter.ExplicitDefaultValue;
            if (value == null) { return $"{REGISTRY}.Resolve<{type}>(default({type})!)"; }

            // 実数は文字列にすると値が変わり得るため、確実に書き表せるものだけを扱う。
            if (value is float or double or decimal) { return null; }

            string literal = SymbolDisplay.FormatPrimitive(value, true, false);
            return $"{REGISTRY}.Resolve<{type}>(({type})({literal}))";
        }

        /// <summary>
        ///     型引数を持つIInjectableか判定する。
        /// </summary>
        private static bool IsInjectableContract(INamedTypeSymbol symbol) =>
            symbol.Name == INJECTABLE_NAME
            && symbol.TypeArguments.Length > 0
            && symbol.ContainingNamespace.ToDisplayString() == PARTITURA_NAMESPACE;

        /// <summary>
        ///     型自身か、それを囲む型に、未確定の型引数があるか判定する。
        /// </summary>
        private static bool ContainsTypeParameter(ITypeSymbol symbol) => symbol switch
        {
            ITypeParameterSymbol => true,
            IArrayTypeSymbol array => ContainsTypeParameter(array.ElementType),
            INamedTypeSymbol named => named.TypeArguments.Any(ContainsTypeParameter)
                || (named.ContainingType != null && ContainsTypeParameter(named.ContainingType)),
            _ => false,
        };

        /// <summary>
        ///     生成コードから名前で参照できる型か判定する。
        /// </summary>
        private static bool CanReference(ITypeSymbol symbol, Compilation compilation)
        {
            switch (symbol)
            {
                case IArrayTypeSymbol array:
                    return CanReference(array.ElementType, compilation);

                case INamedTypeSymbol { TypeKind: not TypeKind.Error, IsAnonymousType: false } named:
                    return compilation.IsSymbolAccessibleWithin(named, compilation.Assembly)
                        && !IsObsoleteError(named)
                        && named.TypeArguments.All(argument => CanReference(argument, compilation))
                        && (named.ContainingType == null || CanReference(named.ContainingType, compilation));

                default:
                    return false;
            }
        }

        /// <summary>
        ///     使うとコンパイルエラーになる <c>[Obsolete(..., true)]</c> が付いているか判定する。
        /// </summary>
        private static bool IsObsoleteError(ISymbol symbol) => symbol.GetAttributes().Any(attribute =>
            attribute.AttributeClass?.ToDisplayString() == "System.ObsoleteAttribute"
            && attribute.ConstructorArguments.Any(argument => argument.Value is true));

        private static string GetName(ITypeSymbol symbol) =>
            symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

        /// <summary>
        ///     登録する文を1つのソースへまとめて出力する。
        /// </summary>
        private static void Emit(
            SourceProductionContext context,
            ImmutableArray<string> injectors,
            ImmutableArray<string> factories)
        {
            // partial宣言や同じ型の生成が複数あっても1回だけ登録し、入力順によらず同じ結果にする。
            string[] statements = injectors
                .Concat(factories)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(statement => statement, StringComparer.Ordinal)
                .ToArray();
            if (statements.Length == 0) { return; }

            StringBuilder builder = new();
            builder.Append("// <auto-generated />\n");
            builder.Append("#nullable disable\n");
            builder.Append("#pragma warning disable\n");
            builder.Append("namespace SymphonyFramework.Generated\n{\n");
            builder.Append("    internal static class InjectionRegistration\n    {\n");
            builder.Append("        [global::UnityEngine.RuntimeInitializeOnLoadMethod(");
            builder.Append("global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]\n");
            builder.Append("        internal static void Register()\n        {\n");
            foreach (string statement in statements)
            {
                builder.Append("            ").Append(statement).Append('\n');
            }

            builder.Append("        }\n    }\n}\n");
            context.AddSource("InjectionRegistration.g.cs", SourceText.From(builder.ToString(), Encoding.UTF8));
        }
    }
}
