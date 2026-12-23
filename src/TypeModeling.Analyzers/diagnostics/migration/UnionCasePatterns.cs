using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>union の Value に当てた pattern が、C# 15 の union への照合でどう当たるかの判定</summary>
/// <remarks>
/// C# 15 は、型を確かめる pattern(型、宣言、型付きの recursive、定数、関係)を Value に当て、他の pattern を union の値そのものに当てる。
/// 型を確かめる pattern で、型がどれかの case 型と pattern で互換なものはそのまま Value に当たる。
/// 互換でない型を確かめる pattern は、<c>{ Value: P }</c> に包んでも C# 15 では誤りになるので書き換えられない
/// </remarks>
internal sealed class UnionCasePatterns
{
    /// <summary>元の tree の semantic model</summary>
    private readonly SemanticModel model;

    /// <summary>union の case 型</summary>
    private readonly ImmutableArray<ITypeSymbol> cases;

    /// <summary>union の case 型に照らす判定</summary>
    /// <param name="model">元の tree の semantic model</param>
    /// <param name="union">照合する union</param>
    internal UnionCasePatterns(SemanticModel model, INamedTypeSymbol union)
    {
        this.model = model;
        cases = UnionTypeSet.CaseTypes(union);
    }

    /// <summary>照合の構文の全ての pattern が C# 15 の union への照合に書き換えられるかの判定</summary>
    /// <param name="node">switch 式、switch 文、is の pattern か型の演算子</param>
    /// <returns>互換でない型を確かめる pattern が無ければ true</returns>
    internal bool Expressible(SyntaxNode node) =>
        node switch
        {
            SwitchExpressionSyntax switchExpression => switchExpression.Arms.All(arm => Expressible(arm.Pattern)),
            SwitchStatementSyntax switchStatement => switchStatement.Sections.SelectMany(section => section.Labels).All(Expressible),
            IsPatternExpressionSyntax isPattern => Expressible(isPattern.Pattern),
            BinaryExpressionSyntax { Right: TypeSyntax type } => Compatible(type),
            _ => false,
        };

    /// <summary>pattern が書き換えずに case の値に当たるかの判定</summary>
    /// <param name="pattern">元の tree の pattern</param>
    /// <returns>型を確かめる pattern で、型が case 型と互換なら true</returns>
    /// <remarks>and は、左が case の値に当たり、左が型を絞るか右も case の値に当たるとき。絞った値に当てた右は書き換えない</remarks>
    internal bool Keeps(PatternSyntax pattern) =>
        pattern switch
        {
            ParenthesizedPatternSyntax parenthesized => Keeps(parenthesized.Pattern),
            UnaryPatternSyntax unary => Keeps(unary.Pattern),
            BinaryPatternSyntax { RawKind: (int)SyntaxKind.OrPattern } binary => Keeps(binary.Left) && Keeps(binary.Right),
            BinaryPatternSyntax binary => Keeps(binary.Left) && (Narrows(binary.Left) || Keeps(binary.Right)),
            TypePatternSyntax typePattern => Compatible(typePattern.Type),
            DeclarationPatternSyntax declaration => Compatible(declaration.Type),
            RecursivePatternSyntax { Type: { } type } => Compatible(type),
            ConstantPatternSyntax constant => KeepsConstant(constant.Expression),
            RelationalPatternSyntax relational => KeepsConstant(relational.Expression),
            _ => false,
        };

    /// <summary>定数か型の式が case の値に当たるかの判定</summary>
    /// <param name="value">元の tree の定数か型の式</param>
    /// <returns>null はどれかの case 型が null を取るとき、他は式の型が case 型と互換なとき true</returns>
    internal bool KeepsConstant(ExpressionSyntax value) =>
        value.IsKind(SyntaxKind.NullLiteralExpression) ? cases.Any(UnionTypeSet.CanBeNull) : Compatible(model.GetTypeInfo(value).Type);

    /// <summary>型がどれかの case 型と pattern で互換かの判定</summary>
    /// <param name="type">元の tree の型</param>
    /// <returns>互換なら true</returns>
    internal bool Compatible(TypeSyntax type) => Compatible(model.GetTypeInfo(type).Type);

    /// <summary>switch 文のラベルが書き換えられるかの判定</summary>
    /// <param name="label">元の tree のラベル</param>
    /// <returns>default、null の定数、互換な定数か型と、書き換えられる pattern のラベルは true</returns>
    private bool Expressible(SwitchLabelSyntax label) =>
        label switch
        {
            CasePatternSwitchLabelSyntax casePattern => Expressible(casePattern.Pattern),
            CaseSwitchLabelSyntax caseLabel => caseLabel.Value.IsKind(SyntaxKind.NullLiteralExpression) || KeepsConstant(caseLabel.Value),
            _ => true,
        };

    /// <summary>pattern が union への pattern に書き換えられるかの判定</summary>
    /// <param name="pattern">元の tree の pattern</param>
    /// <returns>Value に当たる型を確かめる pattern の型が全て case 型と互換なら true</returns>
    /// <remarks>and の左が case の値に当たり型を絞るなら、右は絞った値に当たるので問わない</remarks>
    internal bool Expressible(PatternSyntax pattern) =>
        pattern switch
        {
            ParenthesizedPatternSyntax parenthesized => Expressible(parenthesized.Pattern),
            UnaryPatternSyntax unary => Expressible(unary.Pattern),
            BinaryPatternSyntax { RawKind: (int)SyntaxKind.AndPattern } binary when Keeps(binary.Left) && Narrows(binary.Left) => true,
            BinaryPatternSyntax binary => Expressible(binary.Left) && Expressible(binary.Right),
            ConstantPatternSyntax { Expression: var value } when value.IsKind(SyntaxKind.NullLiteralExpression) => true,
            TypePatternSyntax or DeclarationPatternSyntax or RecursivePatternSyntax { Type: not null } or ConstantPatternSyntax or RelationalPatternSyntax => Keeps(pattern),
            _ => true,
        };

    /// <summary>pattern が照合する値の型を絞るかの判定</summary>
    /// <param name="pattern">pattern</param>
    /// <returns>型を書いた pattern を含めば true</returns>
    private static bool Narrows(PatternSyntax pattern) =>
        pattern switch
        {
            ParenthesizedPatternSyntax parenthesized => Narrows(parenthesized.Pattern),
            BinaryPatternSyntax { RawKind: (int)SyntaxKind.AndPattern } binary => Narrows(binary.Left) || Narrows(binary.Right),
            TypePatternSyntax or DeclarationPatternSyntax => true,
            RecursivePatternSyntax { Type: not null } => true,
            _ => false,
        };

    /// <summary>型がどれかの case 型と pattern で互換かの判定</summary>
    /// <param name="type">型。分からなければ null</param>
    /// <returns>case 型から型への同一、参照、boxing、unboxing、同じ型の Nullable の変換があれば true</returns>
    private bool Compatible(ITypeSymbol? type) =>
        type is not null &&
        cases.Any(caseType =>
        {
            var conversion = model.Compilation.ClassifyConversion(caseType, type);
            return conversion.Exists &&
                !conversion.IsUserDefined &&
                (conversion.IsIdentity || conversion.IsReference || conversion.IsBoxing || conversion.IsUnboxing ||
                 (conversion.IsNullable && TypeLineage.Same(caseType, type)));
        });
}
