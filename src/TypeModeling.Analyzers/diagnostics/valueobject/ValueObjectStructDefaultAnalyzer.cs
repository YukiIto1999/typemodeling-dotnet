using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.ValueObject;

/// <summary>struct の値オブジェクトの Parse を経ない default と引数なしの構築の検出</summary>
/// <remarks>default と引数なしの new を禁じられない struct での Parse の検証を経ない値の作成
/// その値での生成した Value と field の property の InvalidOperationException
/// 別の generator の出力も含む解析</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ValueObjectStructDefaultAnalyzer : DiagnosticAnalyzer
{
    /// <summary>struct の値オブジェクトの default の診断</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD032",
        title: "struct の値オブジェクトの default と引数なしの構築",
        messageFormat: "struct の値オブジェクト '{0}' の default と引数なしの構築は Parse の検証を経ない値を作り、その Value と field の property は InvalidOperationException を投げる。Parse で作る。",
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
        context.ConfigureGeneratedCodeAnalysis(
            GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics
        );
        context.RegisterCompilationStartAction(start =>
        {
            var attribute = start.Compilation.GetTypeByMetadataName(
                ValueObjectContract.AttributeMetadataName
            );
            if (attribute is null)
                return;

            start.RegisterOperationAction(
                operation => Analyze(operation, attribute),
                OperationKind.DefaultValue,
                OperationKind.ObjectCreation
            );
        });
    }

    /// <summary>struct の値オブジェクトの default と引数なしの構築の報告</summary>
    /// <param name="context">operation 解析 context</param>
    /// <param name="attribute">ValueObject 属性の定義</param>
    private static void Analyze(OperationAnalysisContext context, INamedTypeSymbol attribute)
    {
        var type = context.Operation switch
        {
            IDefaultValueOperation operation => operation.Type,
            IObjectCreationOperation { Arguments.IsEmpty: true } operation => operation.Type,
            _ => null,
        };
        if (
            type is INamedTypeSymbol { TypeKind: TypeKind.Struct } valueObject
            && ValueObjectContract.Application(valueObject.OriginalDefinition, attribute)
                is not null
        )
        {
            context.ReportDiagnostic(
                Diagnostic.Create(Rule, context.Operation.Syntax.GetLocation(), valueObject.Name)
            );
        }
    }
}
