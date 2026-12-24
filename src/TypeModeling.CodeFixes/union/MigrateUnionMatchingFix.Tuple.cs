using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Diagnostics.Migration;

namespace TypeModeling.CodeFixes.Union;

/// <summary>組の要素の Value への照合の書き換え</summary>
public sealed partial class MigrateUnionMatchingFix
{
    /// <summary>組の要素の Value への照合と同じ値に当たる要素を union にした組への照合</summary>
    /// <param name="matching">元の tree の照合の構文</param>
    /// <param name="match">照合する組の要素の Value と union</param>
    /// <param name="model">元の tree の semantic model</param>
    /// <returns>要素の .Value を外して Value の位置の pattern を移した照合</returns>
    private static SyntaxNode RewriteTuple(
        SyntaxNode matching,
        UnionValueMatch match,
        SemanticModel model
    )
    {
        var migrations = match.Subjects.ToDictionary(
            subject => subject.Position.GetValueOrDefault(),
            subject => new UnionPatternMigration(model, subject.Union)
        );
        return matching switch
        {
            SwitchExpressionSyntax switchExpression => switchExpression
                .WithArms(
                    SyntaxFactory.SeparatedList(
                        switchExpression.Arms.Select(arm =>
                            arm.WithPattern(RewriteElements(arm.Pattern, migrations))
                        ),
                        switchExpression.Arms.GetSeparators()
                    )
                )
                .WithGoverningExpression(
                    WithoutValues(
                        (TupleExpressionSyntax)switchExpression.GoverningExpression,
                        match.Subjects
                    )
                ),
            SwitchStatementSyntax switchStatement => switchStatement
                .WithSections(
                    SyntaxFactory.List(
                        switchStatement.Sections.Select(section =>
                            section.WithLabels(
                                SyntaxFactory.List(
                                    section.Labels.Select(label =>
                                        label is CasePatternSwitchLabelSyntax casePattern
                                            ? casePattern.WithPattern(
                                                RewriteElements(casePattern.Pattern, migrations)
                                            )
                                            : label
                                    )
                                )
                            )
                        )
                    )
                )
                .WithExpression(
                    WithoutValues((TupleExpressionSyntax)switchStatement.Expression, match.Subjects)
                ),
            IsPatternExpressionSyntax isPattern => isPattern
                .WithPattern(RewriteElements(isPattern.Pattern, migrations))
                .WithExpression(
                    WithoutValues((TupleExpressionSyntax)isPattern.Expression, match.Subjects)
                ),
            _ => matching,
        };
    }

    /// <summary>Value の位置の .Value を外した組</summary>
    /// <param name="tuple">元の tree の照合の対象の組</param>
    /// <param name="subjects">組の要素の Value</param>
    /// <returns>Value の要素を union にした組</returns>
    private static TupleExpressionSyntax WithoutValues(
        TupleExpressionSyntax tuple,
        ImmutableArray<UnionValueSubject> subjects
    ) =>
        tuple.WithArguments(
            SyntaxFactory.SeparatedList(
                tuple.Arguments.Select(
                    (argument, position) =>
                        subjects.FirstOrDefault(subject => subject.Position == position)
                            is { } subject
                            ? argument.WithExpression(UnionPatternSyntax.WithoutValue(subject))
                            : argument
                ),
                tuple.Arguments.GetSeparators()
            )
        );

    /// <summary>組への pattern の Value の位置の pattern を union への pattern に移した pattern</summary>
    /// <param name="pattern">元の tree の組への pattern</param>
    /// <param name="migrations">Value の位置とその union への pattern の書き換え</param>
    /// <returns>位置で照合する pattern の Value の位置を書き換えて名前を外した pattern
    /// 破棄はそのまま</returns>
    private static PatternSyntax RewriteElements(
        PatternSyntax pattern,
        Dictionary<int, UnionPatternMigration> migrations
    ) =>
        pattern switch
        {
            ParenthesizedPatternSyntax parenthesized => parenthesized.WithPattern(
                RewriteElements(parenthesized.Pattern, migrations)
            ),
            UnaryPatternSyntax unary => unary.WithPattern(
                RewriteElements(unary.Pattern, migrations)
            ),
            BinaryPatternSyntax binary => binary
                .WithLeft(RewriteElements(binary.Left, migrations))
                .WithRight(RewriteElements(binary.Right, migrations)),
            RecursivePatternSyntax { PositionalPatternClause: { } clause } recursive =>
                recursive.WithPositionalPatternClause(
                    clause.WithSubpatterns(
                        SyntaxFactory.SeparatedList(
                            clause.Subpatterns.Select(
                                (subpattern, position) =>
                                    migrations.TryGetValue(position, out var migration)
                                        ? subpattern
                                            .WithNameColon(null)
                                            .WithPattern(
                                                migration
                                                    .Rewrite(subpattern.Pattern)
                                                    .WithLeadingTrivia(
                                                        subpattern.GetLeadingTrivia()
                                                    )
                                            )
                                        : subpattern
                            ),
                            clause.Subpatterns.GetSeparators()
                        )
                    )
                ),
            _ => pattern,
        };
}
