using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace TypeModeling.Analyzers.Diagnostics.ResultUsage;

/// <summary>case 型への cast による Result と Option の部分的な取り出しの検出</summary>
/// <remarks>architecture-standard の means/csharp/connection.md が求める Result の規律と、Rust の unwrap を禁じる規律に当たる</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ResultUsageAnalyzer : DiagnosticAnalyzer
{
    /// <summary>Result 型の metadata 名</summary>
    private const string ResultMetadataName = "TypeModeling.Domain.Result`2";

    /// <summary>Option 型の metadata 名</summary>
    private const string OptionMetadataName = "TypeModeling.Domain.Option`1";

    /// <summary>case 型への cast による取り出しの診断</summary>
    private static readonly DiagnosticDescriptor CaseCastRule = new(
        id: "TYPMOD016",
        title: "case 型への cast による Result と Option の取り出し",
        messageFormat: "{0} の Value を case 型へ cast すると、他の case で例外になる。網羅した switch 式、TryGetValue、Match で取り出す。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [CaseCastRule];

    /// <summary>operation 解析の登録</summary>
    /// <param name="context">解析登録 context</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var unions = new[] { ResultMetadataName, OptionMetadataName }
                .Select(start.Compilation.GetTypeByMetadataName)
                .OfType<INamedTypeSymbol>()
                .ToImmutableArray();
            if (unions.IsEmpty)
                return;

            start.RegisterOperationAction(operation => AnalyzeCast(operation, unions), OperationKind.Conversion);
        });
    }

    /// <summary>Result と Option の Value から case 型への明示的な変換の報告</summary>
    /// <param name="context">operation 解析 context</param>
    /// <param name="unions">Result 型と Option 型の定義のうち参照にあるもの</param>
    private static void AnalyzeCast(OperationAnalysisContext context, ImmutableArray<INamedTypeSymbol> unions)
    {
        var conversion = (IConversionOperation)context.Operation;
        if (conversion.IsImplicit || conversion.Operand is not IPropertyReferenceOperation { Property.Name: "Value" } value)
            return;

        var union = value.Property.ContainingType.OriginalDefinition;
        if (unions.Contains(union, SymbolEqualityComparer.Default))
            context.ReportDiagnostic(Diagnostic.Create(CaseCastRule, conversion.Syntax.GetLocation(), union.Name));
    }
}
