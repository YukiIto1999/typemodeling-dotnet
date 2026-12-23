using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Analyzers.Generation.NestedCase;

namespace TypeModeling.Analyzers.Diagnostics.NestedCase;

/// <summary>閉じた型の直下の partial の宣言のうち generator が case にできないものの検査</summary>
/// <remarks>補えない宣言の error
/// 理由: 閉じた型の派生にならない宣言の網羅の照合からの黙った漏れ</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NestedCaseAnalyzer : DiagnosticAnalyzer
{
    /// <summary>基底型を補えない入れ子の case の宣言の診断</summary>
    private static readonly DiagnosticDescriptor NotCompletableRule = new(
        id: "TYPMOD059",
        title: "閉じた型の中の、基底型を補えない入れ子の partial の case の宣言",
        messageFormat: "'{0}' は閉じた型 '{1}' の case にならない。{2}",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [NotCompletableRule];

    /// <summary>型の宣言の解析の登録</summary>
    /// <param name="context">解析登録 context</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterSymbolAction(Analyze, SymbolKind.NamedType);
    }

    /// <summary>閉じた型の直下の partial の宣言の検査</summary>
    /// <param name="context">symbol 解析 context</param>
    private static void Analyze(SymbolAnalysisContext context)
    {
        var nested = (INamedTypeSymbol)context.Symbol;
        if (NestedCaseShape.Classify(nested) != NestedCaseKind.NotCompletable)
            return;

        var closed = nested.ContainingType;
        context.ReportDiagnostic(
            Diagnostic.Create(
                NotCompletableRule,
                nested.Locations.FirstOrDefault(),
                nested.Name,
                closed.Name,
                NestedCaseShape.Obstacle(nested, closed)
            )
        );
    }
}
