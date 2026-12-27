using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>組への照合が要素を位置だけで照合するかの判定</summary>
/// <remarks>
/// 書き換えない pattern: 組全体を束縛する pattern と組を型か property で照合する pattern
/// 理由: 組の型が変わるときの意味の変化
/// </remarks>
internal static class TupleElementPatterns
{
    /// <summary>照合の構文の全ての pattern が組を位置だけで照合するかの判定</summary>
    /// <param name="node">switch 式・switch 文・is の pattern</param>
    /// <param name="arity">組の要素の数</param>
    /// <returns>組を束縛する pattern も型か property で照合する pattern も無ければ true</returns>
    internal static bool Positional(SyntaxNode node, int arity) =>
        node switch
        {
            SwitchExpressionSyntax switchExpression => switchExpression.Arms.All(arm =>
                Positional(arm.Pattern, arity)
            ),
            SwitchStatementSyntax switchStatement => switchStatement
                .Sections.SelectMany(section => section.Labels)
                .All(label =>
                    label switch
                    {
                        CasePatternSwitchLabelSyntax casePattern => Positional(
                            casePattern.Pattern,
                            arity
                        ),
                        CaseSwitchLabelSyntax => false,
                        _ => true,
                    }
                ),
            IsPatternExpressionSyntax isPattern => Positional(isPattern.Pattern, arity),
            _ => false,
        };

    /// <summary>pattern が組を位置だけで照合するかの判定</summary>
    /// <param name="pattern">元の tree の組への pattern</param>
    /// <param name="arity">組の要素の数</param>
    /// <returns>破棄か組を束縛しない位置の pattern とその組み合わせなら true</returns>
    private static bool Positional(PatternSyntax pattern, int arity) =>
        pattern switch
        {
            DiscardPatternSyntax or VarPatternSyntax { Designation: DiscardDesignationSyntax } =>
                true,
            ParenthesizedPatternSyntax parenthesized => Positional(parenthesized.Pattern, arity),
            UnaryPatternSyntax unary => Positional(unary.Pattern, arity),
            BinaryPatternSyntax binary => Positional(binary.Left, arity)
                && Positional(binary.Right, arity),
            RecursivePatternSyntax
            {
                Type: null,
                PropertyPatternClause: null,
                Designation: null or DiscardDesignationSyntax,
                PositionalPatternClause.Subpatterns: var subpatterns,
            } => subpatterns.Count == arity,
            _ => false,
        };
}
