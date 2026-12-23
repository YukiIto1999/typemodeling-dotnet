using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>組の要素の union の Value への照合が要素を union にした組への照合に書き換えられるかの判定</summary>
/// <remarks>
/// 組を位置で照合する pattern の Value の位置の pattern の union への pattern への書き換え
/// 書き換えない pattern: 組全体を束縛する pattern と組を型か property で照合する pattern
/// 理由: 組の型が変わるときの意味の変化
/// </remarks>
internal sealed class TupleElementPatterns
{
    /// <summary>組の要素の数</summary>
    private readonly int arity;

    /// <summary>Value の要素の位置とその union の case の pattern の判定</summary>
    private readonly ImmutableArray<(int Position, UnionCasePatterns Patterns)> elements;

    /// <summary>組の要素の Value の pattern の判定の作成</summary>
    /// <param name="model">元の tree の semantic model</param>
    /// <param name="arity">組の要素の数</param>
    /// <param name="subjects">組の要素の Value</param>
    internal TupleElementPatterns(
        SemanticModel model,
        int arity,
        ImmutableArray<UnionValueSubject> subjects
    )
    {
        this.arity = arity;
        elements =
        [
            .. subjects.Select(subject =>
                (subject.Position ?? 0, new UnionCasePatterns(model, subject.Union))
            ),
        ];
    }

    /// <summary>照合の構文の全ての pattern が要素を union にした組への照合に書き換えられるかの判定</summary>
    /// <param name="node">switch 式・switch 文・is の pattern</param>
    /// <returns>全ての pattern が組を位置で照合し Value の位置の pattern が書き換えられれば true</returns>
    internal bool Expressible(SyntaxNode node) =>
        node switch
        {
            SwitchExpressionSyntax switchExpression => switchExpression.Arms.All(arm =>
                Expressible(arm.Pattern)
            ),
            SwitchStatementSyntax switchStatement => switchStatement
                .Sections.SelectMany(section => section.Labels)
                .All(label =>
                    label switch
                    {
                        CasePatternSwitchLabelSyntax casePattern => Expressible(
                            casePattern.Pattern
                        ),
                        CaseSwitchLabelSyntax => false,
                        _ => true,
                    }
                ),
            IsPatternExpressionSyntax isPattern => Expressible(isPattern.Pattern),
            _ => false,
        };

    /// <summary>組への pattern が書き換えられるかの判定</summary>
    /// <param name="pattern">元の tree の組への pattern</param>
    /// <returns>破棄か組を束縛せず位置で照合し Value の位置の pattern が書き換えられる pattern とその組み合わせなら true</returns>
    private bool Expressible(PatternSyntax pattern) =>
        pattern switch
        {
            DiscardPatternSyntax or VarPatternSyntax { Designation: DiscardDesignationSyntax } =>
                true,
            ParenthesizedPatternSyntax parenthesized => Expressible(parenthesized.Pattern),
            UnaryPatternSyntax unary => Expressible(unary.Pattern),
            BinaryPatternSyntax binary => Expressible(binary.Left) && Expressible(binary.Right),
            RecursivePatternSyntax
            {
                Type: null,
                PropertyPatternClause: null,
                Designation: null or DiscardDesignationSyntax,
                PositionalPatternClause.Subpatterns: var subpatterns,
            } when subpatterns.Count == arity => elements.All(element =>
                element.Patterns.Expressible(subpatterns[element.Position].Pattern)
            ),
            _ => false,
        };
}
