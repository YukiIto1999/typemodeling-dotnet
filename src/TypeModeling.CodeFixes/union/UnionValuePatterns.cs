using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.CodeFixes.Union;

/// <summary>union の値への pattern を Value への同じ意味の pattern に戻す規則</summary>
/// <remarks>
/// <c>{ Value: P }</c> の P への戻し
/// union 型以外の型を確かめる pattern と捨てる pattern のそのままの Value への当て
/// 他の pattern(var・定数・関係・型なしの property と positional)は union の値そのものに当たる pattern
/// Value への同じ意味の pattern の不在
/// </remarks>
internal sealed class UnionValuePatterns
{
    /// <summary>元の tree の semantic model</summary>
    private readonly SemanticModel model;

    /// <summary>照合する union</summary>
    private readonly INamedTypeSymbol union;

    /// <summary>取り消しの token</summary>
    private readonly CancellationToken cancellationToken;

    /// <summary>union の pattern の戻し方</summary>
    /// <param name="model">元の tree の semantic model</param>
    /// <param name="union">照合する union</param>
    /// <param name="cancellationToken">取り消しの token</param>
    internal UnionValuePatterns(
        SemanticModel model,
        INamedTypeSymbol union,
        CancellationToken cancellationToken
    )
    {
        this.model = model;
        this.union = union;
        this.cancellationToken = cancellationToken;
    }

    /// <summary>union の値への pattern と同じ値に当たる Value への pattern</summary>
    /// <param name="pattern">元の tree の pattern</param>
    /// <param name="operand">not か and か or の operand のときの true
    /// 戻した二項の pattern の括弧での包み</param>
    /// <returns>戻した pattern
    /// 戻せないときの null</returns>
    internal PatternSyntax? Unwrap(PatternSyntax pattern, bool operand) =>
        pattern switch
        {
            ParenthesizedPatternSyntax parenthesized => Unwrap(
                parenthesized.Pattern,
                operand: false
            )
                is { } inner
                ? parenthesized.WithPattern(inner)
                : null,
            UnaryPatternSyntax unary => Unwrap(unary.Pattern, operand: true) is { } inner
                ? unary.WithPattern(inner)
                : null,
            BinaryPatternSyntax binary => Unwrap(binary.Left, operand: true) is { } left
            && Unwrap(binary.Right, operand: true) is { } right
                ? binary.WithLeft(left).WithRight(right)
                : null,
            RecursivePatternSyntax recursive when ValueOf(recursive) is { } value => (
                operand && value is BinaryPatternSyntax
                    ? SyntaxFactory.ParenthesizedPattern(value.WithoutTrivia())
                    : value.WithoutTrivia()
            ).WithTriviaFrom(recursive),
            _ => Leaf(pattern),
        };

    /// <summary>switch 式の arm の pattern を戻した arm</summary>
    /// <param name="arms">元の tree の arm</param>
    /// <returns>pattern を戻した arm
    /// どれかを戻せないときの null</returns>
    internal SeparatedSyntaxList<SwitchExpressionArmSyntax>? Unwrap(
        SeparatedSyntaxList<SwitchExpressionArmSyntax> arms
    ) =>
        Every(arms, arm =>
            Unwrap(arm.Pattern, operand: false) is { } pattern ? arm.WithPattern(pattern) : null
        )
            is { } unwrapped
            ? SyntaxFactory.SeparatedList(unwrapped, arms.GetSeparators())
            : null;

    /// <summary>switch 文の節のラベルを戻した節</summary>
    /// <param name="sections">元の tree の節</param>
    /// <returns>ラベルを戻した節
    /// どれかを戻せないときの null</returns>
    internal SyntaxList<SwitchSectionSyntax>? Unwrap(SyntaxList<SwitchSectionSyntax> sections) =>
        Every(sections, section =>
            Unwrap(section.Labels) is { } labels ? section.WithLabels(labels) : null
        )
            is { } unwrapped
            ? SyntaxFactory.List(unwrapped)
            : null;

    /// <summary>型か型の名前の式が union 型以外の型を確かめるかの判定</summary>
    /// <param name="type">元の tree の型か型の名前の式</param>
    /// <returns>型を表して union 型と union 型の nullable でないときの true</returns>
    internal bool TestsCase(ExpressionSyntax type) =>
        model.GetSymbolInfo(type, cancellationToken).Symbol is ITypeSymbol tested
        && !SymbolEqualityComparer.Default.Equals(TypeLineage.WithoutNullable(tested), union);

    /// <summary>全ての要素を写した列</summary>
    /// <param name="sources">写す要素</param>
    /// <param name="map">要素の写し方
    /// 写せないときの null</param>
    /// <returns>写した列
    /// どれかを写せないときの null</returns>
    private static List<TNode>? Every<TSource, TNode>(
        IEnumerable<TSource> sources,
        Func<TSource, TNode?> map
    )
        where TNode : class
    {
        var nodes = new List<TNode>();
        foreach (var source in sources)
        {
            if (map(source) is not { } node)
                return null;
            nodes.Add(node);
        }

        return nodes;
    }

    /// <summary>switch 文の節のラベルと同じ値に当たる Value へのラベル</summary>
    /// <param name="labels">元の tree の節のラベル</param>
    /// <returns>戻したラベル
    /// どれかを戻せないときの null</returns>
    private SyntaxList<SwitchLabelSyntax>? Unwrap(SyntaxList<SwitchLabelSyntax> labels) =>
        Every(labels, label =>
            label switch
            {
                CasePatternSwitchLabelSyntax casePattern => Unwrap(
                    casePattern.Pattern,
                    operand: false
                )
                    is { } pattern
                    ? casePattern.WithPattern(pattern)
                    : null,
                CaseSwitchLabelSyntax caseLabel => TestsCase(caseLabel.Value) ? label : null,
                _ => label,
            }
        )
            is { } unwrapped
            ? SyntaxFactory.List(unwrapped)
            : null;

    /// <summary>not・and・or と <c>{ Value: P }</c> 以外の pattern と同じ値に当たる Value への pattern</summary>
    /// <param name="pattern">元の tree の pattern</param>
    /// <returns>捨てる pattern と union 型以外の型を確かめる pattern でのそのもの
    /// 他の pattern での null</returns>
    private PatternSyntax? Leaf(PatternSyntax pattern) =>
        pattern switch
        {
            DiscardPatternSyntax => pattern,
            TypePatternSyntax typePattern => TestsCase(typePattern.Type) ? pattern : null,
            DeclarationPatternSyntax declaration => !declaration.Type.IsVar
            && TestsCase(declaration.Type)
                ? pattern
                : null,
            RecursivePatternSyntax { Type: { } type } => TestsCase(type) ? pattern : null,
            ConstantPatternSyntax constant => TestsCase(constant.Expression) ? pattern : null,
            _ => null,
        };

    /// <summary><c>{ Value: P }</c> の P</summary>
    /// <param name="recursive">元の tree の property pattern</param>
    /// <returns>型と位置と変数を持たずに Value の一つの member だけを持つときの P
    /// それ以外での null</returns>
    private static PatternSyntax? ValueOf(RecursivePatternSyntax recursive) =>
        recursive
            is {
                Type: null,
                PositionalPatternClause: null,
                Designation: null,
                PropertyPatternClause.Subpatterns: { Count: 1 } subpatterns
            }
        && subpatterns[0]
            is {
                ExpressionColon: NameColonSyntax
                {
                    Name.Identifier.ValueText: UnionTypeSet.ValuePropertyName
                }
            } subpattern
            ? subpattern.Pattern
            : null;
}
