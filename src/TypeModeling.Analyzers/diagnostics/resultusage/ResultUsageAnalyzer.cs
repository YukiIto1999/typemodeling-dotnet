using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.ResultUsage;

/// <summary>case 型への cast による union の部分的な取り出しの検出</summary>
/// <remarks>architecture-standard の means/csharp/connection.md が求める Result の規律と Rust の unwrap を禁じる規律に当たる検査
/// Result と Option から全ての union への拡大</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ResultUsageAnalyzer : DiagnosticAnalyzer
{
    /// <summary>Result 型の metadata 名</summary>
    private const string ResultMetadataName = "TypeModeling.Domain.Result`2";

    /// <summary>Option 型の metadata 名</summary>
    private const string OptionMetadataName = "TypeModeling.Domain.Option`1";

    /// <summary>case を確かめて取り出す method の名前</summary>
    private const string TryGetValueName = "TryGetValue";

    /// <summary>Result と Option の取り出し方</summary>
    private const string DomainRemedy = "網羅した switch 式、TryGetValue、Match で";

    /// <summary>TryGetValue を持つ union の取り出し方</summary>
    private const string TryGetValueRemedy = "網羅した switch 式、型の照合、TryGetValue で";

    /// <summary>TryGetValue を持たない union の取り出し方</summary>
    private const string MatchRemedy = "網羅した switch 式、型の照合で";

    /// <summary>case 型への cast による取り出しの診断</summary>
    private static readonly DiagnosticDescriptor CaseCastRule = new(
        id: "TYPMOD016",
        title: "case 型への cast による union の取り出し",
        messageFormat: "{0} の Value を case 型へ cast すると、他の case で例外になる。{1}取り出す。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [CaseCastRule];

    /// <summary>operation 解析の登録</summary>
    /// <param name="context">解析登録 context</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var domain = new[] { ResultMetadataName, OptionMetadataName }
                .Select(start.Compilation.GetTypeByMetadataName)
                .OfType<INamedTypeSymbol>()
                .ToImmutableArray();
            start.RegisterOperationAction(
                operation => AnalyzeCast(operation, domain),
                OperationKind.Conversion
            );
        });
    }

    /// <summary>union の Value から他の case を持ちうる型への明示的な変換の報告</summary>
    /// <param name="context">operation 解析 context</param>
    /// <param name="domain">Result 型と Option 型の定義のうち参照にあるもの</param>
    private static void AnalyzeCast(
        OperationAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> domain
    )
    {
        var conversion = (IConversionOperation)context.Operation;
        if (
            conversion.IsImplicit
            || conversion.IsTryCast
            || conversion.Operand
                is not IPropertyReferenceOperation
                {
                    Property.Name: UnionTypeSet.ValuePropertyName
                } value
        )
            return;

        var owner = value.Property.ContainingType.OriginalDefinition;
        if (domain.Contains(owner, SymbolEqualityComparer.Default))
        {
            context.ReportDiagnostic(
                Diagnostic.Create(
                    CaseCastRule,
                    conversion.Syntax.GetLocation(),
                    owner.Name,
                    DomainRemedy
                )
            );
            return;
        }

        if (
            value.Instance?.Type is not INamedTypeSymbol union
            || !UnionTypeSet.IsUnion(union)
            || !SymbolEqualityComparer.Default.Equals(
                UnionTypeSet.ValueProperty(union),
                value.Property
            )
            || !MayHoldAnotherCase(context.Compilation, union, conversion.Type)
        )
            return;

        var remedy = union.GetMembers(TryGetValueName).Any() ? TryGetValueRemedy : MatchRemedy;
        context.ReportDiagnostic(
            Diagnostic.Create(CaseCastRule, conversion.Syntax.GetLocation(), union.Name, remedy)
        );
    }

    /// <summary>cast の先の型が受けない case の有無</summary>
    /// <param name="compilation">変換の分類に使う compilation</param>
    /// <param name="union">union 型</param>
    /// <param name="target">cast の先の型</param>
    /// <returns>暗黙の参照か boxing の変換で cast の先へ入らない case 型があるなら true</returns>
    /// <remarks>共通の基底型と object への cast の除外</remarks>
    private static bool MayHoldAnotherCase(
        Compilation compilation,
        INamedTypeSymbol union,
        ITypeSymbol? target
    ) =>
        target is not null
        && UnionTypeSet
            .CaseTypes(union)
            .Any(caseType =>
                compilation.ClassifyCommonConversion(caseType, target)
                    is not { IsImplicit: true, IsUserDefined: false }
            );
}
