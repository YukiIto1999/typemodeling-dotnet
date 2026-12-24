using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.UnionPattern;

/// <summary>C# 15 より前の版での C# 15 の union の照合と意味か可否の変わる pattern の検出</summary>
/// <remarks>
/// C# 15 での union の値への型を確かめる pattern と is の型の演算子の Value への適用
/// それより前の版での同じ書き方による union の値そのものの検査と常に偽か compile error の結果
/// 版を上げたときの意味の変化(TYPMOD026)
/// Roslyn 4.14 と 5.0 が通し Roslyn 5.12 が C# 15 より前の版で error にする union への Value の property pattern(TYPMOD027)
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnionPatternAnalyzer : DiagnosticAnalyzer
{
    /// <summary>union の値への型の pattern の診断</summary>
    private static readonly DiagnosticDescriptor TypePatternRule = new(
        id: "TYPMOD026",
        title: "C# 15 より前の版での union の値への型の pattern の禁止",
        messageFormat: "union '{0}' の値への型の pattern は、C# 15 で Value に当たる意味に変わる。Value に当てる。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>union への Value の property pattern の診断</summary>
    private static readonly DiagnosticDescriptor ValuePatternRule = new(
        id: "TYPMOD027",
        title: "C# 15 より前の版での union への Value の property pattern",
        messageFormat: "union '{0}' への Value の property pattern は、Roslyn 5.12 が C# 15 より前の版で error にする。Value の式に pattern を当てる。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [TypePatternRule, ValuePatternRule];

    /// <summary>pattern と is の型の演算子の解析の登録</summary>
    /// <param name="context">解析登録 context</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterOperationAction(
            AnalyzeTypeTest,
            OperationKind.TypePattern,
            OperationKind.DeclarationPattern,
            OperationKind.RecursivePattern,
            OperationKind.IsType
        );
        context.RegisterOperationAction(AnalyzeSubpattern, OperationKind.PropertySubpattern);
    }

    /// <summary>union の値への型の pattern と is の型の演算子の報告</summary>
    /// <param name="context">operation 解析 context</param>
    private static void AnalyzeTypeTest(OperationAnalysisContext context)
    {
        var operation = context.Operation;
        if (
            CSharp15.HasUnions(operation.Syntax.SyntaxTree)
            || TestedUnion(operation) is not { } union
        )
            return;

        var location = operation.Syntax is BinaryExpressionSyntax { Right: var type }
            ? type.GetLocation()
            : operation.Syntax.GetLocation();
        context.ReportDiagnostic(Diagnostic.Create(TypePatternRule, location, union.Name));
    }

    /// <summary>union への Value の property pattern の報告</summary>
    /// <param name="context">operation 解析 context</param>
    /// <remarks>compiler が入れ子の property pattern として表す拡張の property pattern の各段への段ごとの到達</remarks>
    private static void AnalyzeSubpattern(OperationAnalysisContext context)
    {
        var subpattern = (IPropertySubpatternOperation)context.Operation;
        if (
            CSharp15.HasUnions(subpattern.Syntax.SyntaxTree)
            || AccessedUnion(subpattern) is not { } union
        )
            return;

        context.ReportDiagnostic(
            Diagnostic.Create(ValuePatternRule, subpattern.Member.Syntax.GetLocation(), union.Name)
        );
    }

    /// <summary>property pattern が Value を参照する union 型</summary>
    /// <param name="subpattern">property pattern の一つの member の pattern</param>
    /// <returns>union 型の Value を参照するならその union 型
    /// それ以外は null</returns>
    /// <remarks>
    /// Roslyn 4.14 と 5.0 での union 型の property としての Value の束縛
    /// Roslyn 5.9 以降の C# 15 より前の版でも union を unwrap した束縛
    /// object に Value が無いことによる member の不正な operation
    /// </remarks>
    private static INamedTypeSymbol? AccessedUnion(IPropertySubpatternOperation subpattern) =>
        subpattern.Member switch
        {
            IPropertyReferenceOperation
            {
                Property.Name: UnionTypeSet.ValuePropertyName,
                Instance.Type: var receiver
            } => UnionOf(receiver),
            IInvalidOperation
            {
                Syntax: IdentifierNameSyntax
                {
                    Identifier.ValueText: UnionTypeSet.ValuePropertyName
                }
            } when subpattern.Parent is IPatternOperation parent => UnionOf(
                TypeLineage.WithoutNullable(parent.InputType)
            ),
            _ => null,
        };

    /// <summary>型を確かめる pattern か is の型の演算子が調べる union の値</summary>
    /// <param name="operation">pattern か is の型の演算子</param>
    /// <returns>入力が union 型か union 型の nullable で union 型そのもの以外の型を調べるならその union 型
    /// var と型を書かない property と positional の pattern は null</returns>
    /// <remarks>union 型そのものを調べる pattern の C# 15 での error と意味を変えずに残らないこと
    /// Pet { Value: … } の TYPMOD027 による扱い</remarks>
    private static INamedTypeSymbol? TestedUnion(IOperation operation) =>
        operation switch
        {
            ITypePatternOperation pattern => UnionOf(pattern.InputType, pattern.MatchedType),
            IDeclarationPatternOperation { MatchesNull: false } pattern => UnionOf(
                pattern.InputType,
                pattern.MatchedType
            ),
            IRecursivePatternOperation
            {
                Syntax: RecursivePatternSyntax { Type: not null }
            } pattern => UnionOf(pattern.InputType, pattern.MatchedType),
            IIsTypeOperation isType => UnionOf(isType.ValueOperand.Type, isType.TypeOperand),
            _ => null,
        };

    /// <summary>型が表す union 型</summary>
    /// <param name="type">判定する型</param>
    /// <returns>union 型ならその型
    /// それ以外は null</returns>
    private static INamedTypeSymbol? UnionOf(ITypeSymbol? type) =>
        type is INamedTypeSymbol named && UnionTypeSet.IsUnion(named) ? named : null;

    /// <summary>pattern の入力の型が表す union 型</summary>
    /// <param name="input">pattern の入力の型</param>
    /// <param name="matched">pattern が調べる型</param>
    /// <returns>入力が union 型か union 型の nullable で調べる型が union 型そのものでなければその union 型
    /// それ以外は null</returns>
    private static INamedTypeSymbol? UnionOf(ITypeSymbol? input, ITypeSymbol? matched) =>
        TypeLineage.WithoutNullable(input) is INamedTypeSymbol named
        && UnionTypeSet.IsUnion(named)
        && !(TypeLineage.WithoutNullable(matched) is { } type && TypeLineage.Same(type, named))
            ? named
            : null;
}
