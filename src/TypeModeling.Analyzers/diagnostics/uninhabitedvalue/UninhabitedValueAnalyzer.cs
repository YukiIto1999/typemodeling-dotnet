using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.UninhabitedValue;

/// <summary>Never と値を持たない struct の値の null・default・cast・引数なしの構築による作成の検出</summary>
/// <remarks>
/// 値を持たない型の Never
/// 網羅の判定での Never と値を持たない case の起こりえない値としての見なし
/// 参照型の Never の値に持てる null と struct の値に持てる default
/// その値を作る式の禁止による網羅の前提の保護
/// 許可: 値を作らない完了しない throw 式
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UninhabitedValueAnalyzer : DiagnosticAnalyzer
{
    /// <summary>値を持たない型の値の構築の診断</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD029",
        title: "値を持たない型の値の構築",
        messageFormat: "'{0}' は値を持たない型で、null、default、cast、引数なしの構築で値を作れない。完了しない式は throw 式で書く。",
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
        context.RegisterOperationAction(
            Analyze,
            OperationKind.Conversion,
            OperationKind.DefaultValue,
            OperationKind.ObjectCreation
        );
    }

    /// <summary>値を持たない型の値を作る式の報告</summary>
    /// <param name="context">operation 解析 context</param>
    private static void Analyze(OperationAnalysisContext context)
    {
        var type = context.Operation switch
        {
            IConversionOperation conversion when CreatesNever(conversion) => conversion.Type,
            IDefaultValueOperation { Type: var created } when IsNeverOrUninhabitedStruct(created) =>
                created,
            IObjectCreationOperation
            {
                Constructor.Parameters.IsEmpty: true,
                Type: { IsValueType: true } created
            } when Uninhabited.Is(created) => created,
            _ => null,
        };
        if (type is not null)
            context.ReportDiagnostic(
                Diagnostic.Create(
                    Rule,
                    context.Operation.Syntax.GetLocation(),
                    type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)
                )
            );
    }

    /// <summary>Never への変換が Never の値を作るかの判定</summary>
    /// <param name="conversion">変換</param>
    /// <returns>Never でない式から Never への変換なら true
    /// 完了しない throw 式は false</returns>
    /// <remarks>Never の sealed と暗黙に変換できる型の欠如
    /// 当たるもの: null と default の暗黙の変換・cast・as・利用者の変換の演算子</remarks>
    private static bool CreatesNever(IConversionOperation conversion) =>
        Uninhabited.IsNever(conversion.Type)
        && conversion.Operand is not IThrowOperation
        && !Uninhabited.IsNever(conversion.Operand.Type);

    /// <summary>default が値を持たない型の値になるかの判定</summary>
    /// <param name="type">default の型</param>
    /// <returns>Never か値を持たない struct なら true</returns>
    private static bool IsNeverOrUninhabitedStruct(ITypeSymbol? type) =>
        Uninhabited.IsNever(type) || (type is { IsValueType: true } && Uninhabited.Is(type));
}
