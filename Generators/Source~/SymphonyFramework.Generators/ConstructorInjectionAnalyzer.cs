using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace SymphonyFramework.Generators
{
    /// <summary>
    ///     Partitura.CreateInstanceで必ず失敗する型を、コンパイル時に警告する。
    /// </summary>
    /// <remarks>
    ///     実行時の結果は変えない。確実に失敗すると言えない型には何も出さない。
    ///     依存が登録されているかは実行時まで決まらないため、ここでは調べない。
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class ConstructorInjectionAnalyzer : DiagnosticAnalyzer
    {
        /// <inheritdoc />
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
            ImmutableArray.Create(_notCreatable, _noPublicConstructor, _ambiguousConstructor, _circularDependency);

        /// <inheritdoc />
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(static startContext =>
            {
                // Unityは参照するすべてのアセンブリで動かすため、対象の型が見えるかを先に確かめる。
                INamedTypeSymbol? partitura = startContext.Compilation.GetTypeByMetadataName(PARTITURA_METADATA_NAME);
                if (partitura == null) { return; }

                startContext.RegisterOperationAction(
                    operationContext => AnalyzeInvocation(operationContext, partitura),
                    OperationKind.Invocation);
            });
        }

        private const string PARTITURA_METADATA_NAME = "SymphonyFramework.PartituraModule.Partitura";
        private const string CREATE_INSTANCE_NAME = "CreateInstance";
        private const string CATEGORY = "SymphonyFramework.Partitura";

        private static readonly DiagnosticDescriptor _notCreatable = new(
            "SYMPHONY0001",
            "CreateInstanceで生成できない型です",
            "{0} は抽象型、interface、値型のいずれかのため、Partitura.CreateInstanceで生成できません。",
            CATEGORY,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        private static readonly DiagnosticDescriptor _noPublicConstructor = new(
            "SYMPHONY0002",
            "publicなコンストラクタがありません",
            "{0} にpublicなコンストラクタが無いため、Partitura.CreateInstanceで生成できません。",
            CATEGORY,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        private static readonly DiagnosticDescriptor _ambiguousConstructor = new(
            "SYMPHONY0003",
            "使うコンストラクタを1つに決められません",
            "{0} には引数{1}件のpublicなコンストラクタが{2}個あり、どれを使うか決められません。publicなコンストラクタを1つに絞るか、引数の数を変えてください。",
            CATEGORY,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        private static readonly DiagnosticDescriptor _circularDependency = new(
            "SYMPHONY0004",
            "コンストラクタの依存が循環しています",
            "コンストラクタの依存が循環しているため、{0} を生成する順序がありません: {1}。一方の依存をIInjectableで後から受け取ってください。",
            CATEGORY,
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        /// <summary>
        ///     CreateInstanceの呼び出し1件について、生成する型を調べる。
        /// </summary>
        /// <param name="context"> 呼び出しの解析コンテキスト。 </param>
        /// <param name="partitura"> Partituraの型。 </param>
        private static void AnalyzeInvocation(OperationAnalysisContext context, INamedTypeSymbol partitura)
        {
            IInvocationOperation invocation = (IInvocationOperation)context.Operation;
            if (invocation.TargetMethod.Name != CREATE_INSTANCE_NAME
                || !SymbolEqualityComparer.Default.Equals(invocation.TargetMethod.ContainingType, partitura))
            {
                return;
            }

            // 変数で渡された型と、呼び出し側の型引数は、ここでは決まらない。
            if (GetCreatedType(invocation) is not INamedTypeSymbol { TypeKind: not TypeKind.Error } type) { return; }

            Diagnostic? diagnostic = CreateDiagnostic(type, invocation.Syntax.GetLocation());
            if (diagnostic != null) { context.ReportDiagnostic(diagnostic); }
        }

        /// <summary>
        ///     呼び出しから、生成する型を取り出す。
        /// </summary>
        /// <returns> 生成する型。コンパイル時に決まらない場合はnull。 </returns>
        private static ITypeSymbol? GetCreatedType(IInvocationOperation invocation)
        {
            if (invocation.TargetMethod.TypeArguments.Length == 1) { return invocation.TargetMethod.TypeArguments[0]; }

            return invocation.Arguments.Length == 1 && invocation.Arguments[0].Value is ITypeOfOperation typeOf
                ? typeOf.TypeOperand
                : null;
        }

        /// <summary>
        ///     型を調べ、必ず失敗する場合に警告を作る。
        /// </summary>
        /// <returns> 警告。問題が無い場合はnull。 </returns>
        private static Diagnostic? CreateDiagnostic(INamedTypeSymbol type, Location location)
        {
            string name = type.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat);
            if (type.IsAbstract || type.IsValueType || type.TypeKind == TypeKind.Interface)
            {
                return Diagnostic.Create(_notCreatable, location, name);
            }

            // 以下は、実行時のConstructionPlannerと同じ規則で判定する。
            IMethodSymbol[] constructors = type.InstanceConstructors
                .Where(constructor => constructor.DeclaredAccessibility == Accessibility.Public)
                .ToArray();
            if (constructors.Length == 0) { return Diagnostic.Create(_noPublicConstructor, location, name); }

            int maxCount = constructors.Max(constructor => constructor.Parameters.Length);
            int tiedCount = constructors.Count(constructor => constructor.Parameters.Length == maxCount);
            if (tiedCount > 1) { return Diagnostic.Create(_ambiguousConstructor, location, name, maxCount, tiedCount); }

            List<INamedTypeSymbol> path = new();
            return FindCycle(type, path, new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default))
                ? Diagnostic.Create(
                    _circularDependency,
                    location,
                    name,
                    string.Join(" → ", path.Select(item => item.Name)))
                : null;
        }

        /// <summary>
        ///     必須の引数をたどり、循環する依存を探す。
        /// </summary>
        /// <param name="type"> たどる型。 </param>
        /// <param name="path"> 起点から現在までの型。見つかった場合は循環の全体になる。 </param>
        /// <param name="completed"> 循環しないと分かった型。 </param>
        /// <returns> 循環が見つかった場合はtrue。 </returns>
        private static bool FindCycle(
            INamedTypeSymbol type,
            List<INamedTypeSymbol> path,
            HashSet<INamedTypeSymbol> completed)
        {
            int start = path.FindIndex(item => SymbolEqualityComparer.Default.Equals(item, type));
            if (start >= 0)
            {
                // 循環に入るまでの経路を除き、循環そのものだけを残す。
                path.RemoveRange(0, start);
                path.Add(type);
                return true;
            }

            if (completed.Contains(type)) { return false; }

            path.Add(type);
            if (GetOnlyConstructor(type) is IMethodSymbol constructor)
            {
                foreach (IParameterSymbol parameter in constructor.Parameters)
                {
                    // 既定値のある引数は、登録が無くても生成を妨げない。
                    if (parameter.HasExplicitDefaultValue
                        || parameter.Type is not INamedTypeSymbol { TypeKind: TypeKind.Class, IsAbstract: false } dependency)
                    {
                        continue;
                    }

                    if (FindCycle(dependency, path, completed)) { return true; }
                }
            }

            path.RemoveAt(path.Count - 1);
            completed.Add(type);
            return false;
        }

        /// <summary>
        ///     型を生成する手段が1つのpublicなコンストラクタだけの場合に、それを返す。
        /// </summary>
        /// <returns> 唯一のコンストラクタ。他の生成手段があり得る場合はnull。 </returns>
        private static IMethodSymbol? GetOnlyConstructor(INamedTypeSymbol type)
        {
            // recordのコピー用コンストラクタは、新しく生成する手段にならない。
            IMethodSymbol[] constructors = type.InstanceConstructors
                .Where(constructor => !constructor.IsImplicitlyDeclared || constructor.Parameters.Length == 0)
                .ToArray();
            return constructors.Length == 1 && constructors[0].DeclaredAccessibility == Accessibility.Public
                ? constructors[0]
                : null;
        }
    }
}
