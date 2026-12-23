using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.UninhabitedValue;

/// <summary>Never と値を持たない struct の値を、null、default、cast、引数なしの構築で作ることの検出</summary>
/// <remarks>
/// Never は値を持たない型で、網羅の判定は Never と値を持たない case を起こりえないとみなす。
/// 参照型の Never は null を、struct は default を値に持てるので、その値を作る式を禁じて網羅の前提を守る。
/// 完了しない throw 式は値を作らないので許す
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
        isEnabledByDefault: true);

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>operation 解析の登録</summary>
    /// <param name="context">解析登録 context</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterOperationAction(Analyze, OperationKind.Conversion, OperationKind.DefaultValue, OperationKind.ObjectCreation);
    }

    /// <summary>値を持たない型の値を作る式の報告</summary>
    /// <param name="context">operation 解析 context</param>
    private static void Analyze(OperationAnalysisContext context)
    {
        var type = context.Operation switch
        {
            IConversionOperation conversion when CreatesNever(conversion) => conversion.Type,
            IDefaultValueOperation { Type: var created } when IsNeverOrUninhabitedStruct(created) => created,
            IObjectCreationOperation { Constructor.Parameters.IsEmpty: true, Type: { IsValueType: true } created } when Uninhabited.Is(created) => created,
            _ => null,
        };
        if (type is not null)
            context.ReportDiagnostic(Diagnostic.Create(Rule, context.Operation.Syntax.GetLocation(), type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
    }

    /// <summary>Never への変換が Never の値を作るかの判定</summary>
    /// <param name="conversion">変換</param>
    /// <returns>Never でない式から Never への変換なら true。throw 式は完了しないので false</returns>
    /// <remarks>Never は sealed で暗黙に変換できる型を持たないので、null と default の暗黙の変換、cast、as、利用者の変換の演算子がここに当たる</remarks>
    private static bool CreatesNever(IConversionOperation conversion) =>
        Uninhabited.IsNever(conversion.Type)
        && conversion.Operand is not IThrowOperation
        && !Uninhabited.IsNever(conversion.Operand.Type);

    /// <summary>default が値を持たない型の値になるかの判定</summary>
    /// <param name="type">default の型</param>
    /// <returns>Never か、値を持たない struct なら true</returns>
    private static bool IsNeverOrUninhabitedStruct(ITypeSymbol? type) =>
        Uninhabited.IsNever(type) || (type is { IsValueType: true } && Uninhabited.Is(type));
}
