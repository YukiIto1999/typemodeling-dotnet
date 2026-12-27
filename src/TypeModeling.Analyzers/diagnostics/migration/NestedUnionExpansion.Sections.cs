using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>外側の switch 文の節の展開</summary>
internal sealed partial class NestedUnionExpansion
{
    /// <summary>層の節を展開して他の節のラベルを移した switch 文</summary>
    /// <param name="switchStatement">元の tree の外側の switch 文</param>
    /// <returns>節を書き換えた switch 文</returns>
    internal SwitchStatementSyntax Sections(SwitchStatementSyntax switchStatement) =>
        switchStatement.WithSections(
            SyntaxFactory.List(
                switchStatement.Sections.SelectMany(section =>
                    layers.TryGetValue(section, out var layer)
                        ? ExpandSection(section, layer)
                        :
                        [
                            section.WithLabels(
                                SyntaxFactory.List(section.Labels.Select(outer.Rewrite))
                            ),
                        ]
                )
            )
        );

    /// <summary>層の節の内側の節ごとの節</summary>
    /// <param name="section">元の tree の層の節</param>
    /// <param name="layer">節の層</param>
    /// <returns>内側の節の文を持つ節
    /// 内側の default の節は最後</returns>
    private List<SwitchSectionSyntax> ExpandSection(
        SwitchSectionSyntax section,
        LayeredUnionMatch layer
    )
    {
        var inner = (SwitchStatementSyntax)layer.Inner;
        var migration = new UnionPatternMigration(model, layer.Subject);
        var width =
            inner.Sections.Count == 0
                ? 0
                : UnionPatternSyntax.Column(inner.Sections[0].SpanStart, inner)
                    - UnionPatternSyntax.Column(section.SpanStart, section);
        var ordered = inner
            .Sections.OrderBy(innerSection =>
                innerSection.Labels.Any(label => label is DefaultSwitchLabelSyntax)
            )
            .ToList();
        var expanded = ordered
            .Select(innerSection =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var used = LayeredUnionMatching.Uses(innerSection, layer.Variable, model);
                var dedented = UnionPatternSyntax.Dedent(innerSection, width);
                var labels = innerSection.Labels.Select(
                    (label, index) => Label(label, dedented.Labels[index], layer, migration, used)
                );
                return SyntaxFactory
                    .SwitchSection(
                        SyntaxFactory.List<SwitchLabelSyntax>(labels),
                        Statements(dedented.Statements)
                    )
                    .WithAdditionalAnnotations(layer.Part);
            })
            .ToList();
        var (ending, dropped) = Ending(
            expanded[expanded.Count - 1].GetTrailingTrivia(),
            section.GetTrailingTrivia()
        );
        expanded[expanded.Count - 1] = expanded[expanded.Count - 1].WithTrailingTrivia(ending);
        expanded[0] = expanded[0]
            .WithLeadingTrivia(
                Leading(
                    section,
                    inner.OpenBraceToken,
                    inner.CloseBraceToken,
                    dropped.Concat(ordered[0].GetLeadingTrivia())
                )
            );
        return expanded;
    }

    /// <summary>内側のラベルを外側の照合に移したラベル</summary>
    /// <param name="label">元の tree の内側のラベル</param>
    /// <param name="dedented">字下げを直した内側のラベル</param>
    /// <param name="layer">ラベルの層</param>
    /// <param name="migration">内側の union の pattern の移し方</param>
    /// <param name="used">節が外側の case の変数を使うなら true</param>
    /// <returns><c>case T { M: P } [d]:</c>
    /// default での <c>case T [d]:</c></returns>
    private CasePatternSwitchLabelSyntax Label(
        SwitchLabelSyntax label,
        SwitchLabelSyntax dedented,
        LayeredUnionMatch layer,
        UnionPatternMigration migration,
        bool used
    )
    {
        PatternSyntax pattern = label switch
        {
            CasePatternSwitchLabelSyntax casePattern => Pattern(
                layer,
                migration.Rewrite(casePattern.Pattern),
                used
            ),
            CaseSwitchLabelSyntax caseLabel => Pattern(
                layer,
                migration.Rewrite(caseLabel.Value),
                used
            ),
            _ => used ? layer.Pattern : SyntaxFactory.TypePattern(layer.Pattern.Type),
        };
        return dedented switch
        {
            CasePatternSwitchLabelSyntax casePattern => casePattern
                .WithKeyword(Spaced(casePattern.Keyword))
                .WithPattern(
                    Separated(pattern.WithTriviaFrom(casePattern.Pattern), casePattern.WhenClause)
                ),
            CaseSwitchLabelSyntax caseLabel => SyntaxFactory.CasePatternSwitchLabel(
                Spaced(caseLabel.Keyword),
                pattern.WithTriviaFrom(caseLabel.Value),
                whenClause: null,
                caseLabel.ColonToken
            ),
            _ => SyntaxFactory.CasePatternSwitchLabel(
                SyntaxFactory.Token(
                    dedented.GetLeadingTrivia(),
                    SyntaxKind.CaseKeyword,
                    SyntaxFactory.TriviaList(SyntaxFactory.Space)
                ),
                pattern.WithoutTrivia(),
                whenClause: null,
                dedented.ColonToken
            ),
        };
    }

    /// <summary>後ろの pattern と続かない case の keyword</summary>
    /// <param name="keyword">元の tree のラベルの case</param>
    /// <returns>後ろに空白か改行の無いときの空白を足した case</returns>
    /// <remarks>元のラベルでの <c>case"x":</c> と <c>case{ }:</c> の形</remarks>
    private static SyntaxToken Spaced(SyntaxToken keyword) =>
        keyword.HasTrailingTrivia ? keyword : keyword.WithTrailingTrivia(SyntaxFactory.Space);

    /// <summary>外側の switch に移す内側の節の文</summary>
    /// <param name="statements">字下げを直した内側の節の文</param>
    /// <returns>節の局所変数か局所関数を宣言するときの block に包んだ文か他のそのもの</returns>
    /// <remarks>switch の節の局所は switch の全ての節に見える範囲
    /// 外側の他の節との名前の衝突を避ける包み</remarks>
    private static SyntaxList<StatementSyntax> Statements(SyntaxList<StatementSyntax> statements) =>
        statements.Any(statement =>
            statement is LocalDeclarationStatementSyntax or LocalFunctionStatementSyntax
        )
            ? SyntaxFactory.SingletonList<StatementSyntax>(
                SyntaxFactory
                    .Block(statements)
                    .WithAdditionalAnnotations(UnionMatchRewrite.Unformatted)
            )
            : statements;
}
