using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>switch 文の節の層の判定</summary>
public static partial class LayeredUnionMatching
{
    /// <summary>switch 文の層の節</summary>
    /// <param name="section">外側の節</param>
    /// <param name="subject">外側の照合の対象</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>層なら層
    /// それ以外は null</returns>
    private static LayeredUnionMatch? Section(
        SwitchSectionSyntax section,
        UnionValueSubject subject,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        if (
            section.Labels.Count != 1
            || section.Labels[0] is not CasePatternSwitchLabelSyntax { WhenClause: null } label
            || Declaration(label.Pattern, subject) is not { } pattern
            || OnlySwitch(section) is not { Sections.Count: > 0 } inner
            || UnionValueMatching.HasGoto(inner)
            || Layer(section, pattern, inner, model, cancellationToken) is not { } layer
            || !KeepsDefault(layer, model, cancellationToken)
            || (
                section.Statements.Count > 1
                && section.Parent is SwitchStatementSyntax outer
                && MayFallThrough(
                    layer,
                    [
                        .. MatchRows.Of(
                            outer.Sections.Where(other =>
                                other.SpanStart > section.SpanStart
                                || other.Labels.Any(label => label is DefaultSwitchLabelSyntax)
                            ),
                            model,
                            cancellationToken
                        ),
                    ],
                    model,
                    cancellationToken
                )
            )
        )
            return null;

        return inner.Sections.Any(innerSection =>
            innerSection.Labels.Count > 1 && Uses(innerSection, layer.Variable, model)
        )
            ? null
            : layer;
    }

    /// <summary>節の唯一の処理である switch 文</summary>
    /// <param name="section">外側の節</param>
    /// <returns>節の文が switch 文と break か全ての節が抜けるときの switch 文だけならその switch 文
    /// それ以外は null</returns>
    private static SwitchStatementSyntax? OnlySwitch(SwitchSectionSyntax section) =>
        section.Statements.Count == 1
        || (section.Statements.Count == 2 && section.Statements[1] is BreakStatementSyntax)
            ? section.Statements[0] as SwitchStatementSyntax
            : null;

    /// <summary>内側の default が外側の case のラベルになっても当たる値が残るかの判定</summary>
    /// <param name="layer">switch 文の層</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>内側に default が無いか default の他の節の覆わない値があるなら true
    /// 理由: 当たる値の残らない case のラベルだけに出るエラー</returns>
    private static bool KeepsDefault(
        LayeredUnionMatch layer,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        var rows = MatchRows.Of(layer.Inner, model, cancellationToken);
        return rows.All(row => row.Matcher is not null)
            || MatchRows.AllReachable(
                rows,
                ValueKind.All(layer.Subject.Union),
                [],
                model.Compilation
            );
    }

    /// <summary>内側のどの行にも合わない値が外側の後の行へ進みうるかの判定</summary>
    /// <param name="layer">層</param>
    /// <param name="later">層の後に試す外側の行</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>内側の行が union の全ての値を覆わず後の行のどれかが外側の case の値に合いうるなら true</returns>
    private static bool MayFallThrough(
        LayeredUnionMatch layer,
        ImmutableArray<MatchRow> later,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        var matched = ValueKind.Of(layer.Variable.Type);
        return later.Any(row => row.Fit(matched, model.Compilation) != PatternFit.Never)
            && !MatchRows.Cover(
                MatchRows.Of(layer.Inner, model, cancellationToken),
                ValueKind.All(layer.Subject.Union),
                model.Compilation
            );
    }
}
