using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.UninitializedUnion;

/// <summary>default と引数なしの構築による case を持たない union の値の検出</summary>
/// <remarks>
/// 必ずどれかの case を持つ union の値
/// Result と case 型を並べて宣言した union の struct の default の null の Value
/// null を取る case 型が無いときのどの case にも当たらない値
/// 対象外: default が None に当たる Option と利用者が default を定める custom union
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UninitializedUnionAnalyzer : DiagnosticAnalyzer
{
    /// <summary>Result 型の metadata 名</summary>
    private const string ResultMetadataName = "TypeModeling.Domain.Result`2";

    /// <summary>case を持たない union の値の診断</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD015",
        title: "case を持たない union の値の構築",
        messageFormat: "default の '{0}' はどの case も持たない値になる。case の値から構築する。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>operation 解析の登録</summary>
    /// <param name="context">解析登録 context</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var result = start.Compilation.GetTypeByMetadataName(ResultMetadataName);
            start.RegisterOperationAction(
                operation => Analyze(operation, result),
                OperationKind.DefaultValue,
                OperationKind.ObjectCreation
            );
        });
    }

    /// <summary>default と引数なしの構築による case を持たない union の値の報告</summary>
    /// <param name="context">operation 解析 context</param>
    /// <param name="result">Result 型の定義
    /// 参照に無ければ null</param>
    private static void Analyze(OperationAnalysisContext context, INamedTypeSymbol? result)
    {
        var type = context.Operation switch
        {
            IDefaultValueOperation operation => operation.Type,
            IObjectCreationOperation { Constructor.Parameters.IsEmpty: true } operation =>
                operation.Type,
            _ => null,
        };
        if (
            type is INamedTypeSymbol { TypeKind: TypeKind.Struct } union
            && DefaultHasNoCase(union, result)
        )
            context.ReportDiagnostic(
                Diagnostic.Create(Rule, context.Operation.Syntax.GetLocation(), union.Name)
            );
    }

    /// <summary>default の値がどの case にも当たらない union かの判定</summary>
    /// <param name="type">default を作る struct</param>
    /// <param name="result">Result 型の定義
    /// 参照に無ければ null</param>
    /// <returns>Result か null を取る case 型の無い case 型を並べて宣言した union なら true</returns>
    private static bool DefaultHasNoCase(INamedTypeSymbol type, INamedTypeSymbol? result) =>
        SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, result)
        || (
            UnionTypeSet.IsUnion(type)
            && UnionTypeSet.IsDeclaredUnion(type)
            && !UnionTypeSet.HasDeclaredNullableCase(type)
        );
}
