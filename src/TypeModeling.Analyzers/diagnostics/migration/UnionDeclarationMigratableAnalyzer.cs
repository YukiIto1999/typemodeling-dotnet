using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Analyzers.Generation.Union;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>C# 15 の union 宣言に書き換えられる [Union] と partial void Case の宣言の報告</summary>
/// <remarks>
/// <c>[Union] partial struct Pet { partial void Case(Cat value); partial void Case(Dog value); }</c> は
/// C# 15 での <c>partial union Pet(Cat, Dog);</c> と同じ型の宣言
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnionDeclarationMigratableAnalyzer : DiagnosticAnalyzer
{
    /// <summary>case 型を表示する nullable の注釈を保つ短い書式</summary>
    private static readonly SymbolDisplayFormat CaseTypeFormat =
        SymbolDisplayFormat.MinimallyQualifiedFormat.AddMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier
        );

    /// <summary>書き換えられる宣言の診断</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD301",
        title: "C# 15 の union 宣言に書き換えられる [Union] の宣言",
        messageFormat: "[Union] と Case で宣言した '{0}' は、C# 15 の union 宣言 'union {0}({1})' に書き換えられる。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true
    );

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>型の宣言の解析の登録</summary>
    /// <param name="context">解析登録 context</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterSymbolAction(Analyze, SymbolKind.NamedType);
    }

    /// <summary>Case の宣言を並べる型の宣言の名前への報告</summary>
    /// <param name="context">symbol 解析 context</param>
    private static void Analyze(SymbolAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (
            UnionDeclarationMigration.Migratable(type, context.CancellationToken)
            is not { Declaration: var declaration }
        )
            return;

        var caseTypes = UnionDeclarationShape
            .CaseMethods(type)
            .Select(method => method.Parameters[0].Type.ToDisplayString(CaseTypeFormat));
        context.ReportDiagnostic(
            Diagnostic.Create(
                Rule,
                declaration.Identifier.GetLocation(),
                type.Name,
                string.Join(", ", caseTypes)
            )
        );
    }
}
