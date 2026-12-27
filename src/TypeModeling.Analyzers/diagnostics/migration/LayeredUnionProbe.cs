using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Exhaustiveness;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>展開しても照合の結果の変わらない層の compiler の判定による選別</summary>
/// <param name="node">元の tree の外側の switch 式か switch 文</param>
/// <param name="match">形だけで選んだ層を持つ外側の照合</param>
/// <param name="compilation">試験の tree に差し替える元の compilation</param>
/// <param name="model">元の tree の semantic model</param>
/// <param name="cancellationToken">取り消しの token</param>
/// <remarks>
/// 除く層: 展開した arm か節にエラーの出るもの
/// 除く層: 内側が覆わない値を外側の後の行が扱うもの
/// 理由: 内側のどの行にも合わない値の外側の switch からの脱出か例外と展開した後の行への進行の違い
/// </remarks>
internal sealed class LayeredUnionProbe(
    SyntaxNode node,
    LayeredUnionMatches match,
    ProbeCompilation compilation,
    SemanticModel model,
    CancellationToken cancellationToken
)
{
    /// <summary>結果を変えずに展開できる層だけを持つ照合</summary>
    /// <returns>選別した層を持つ照合
    /// 層が残らないか展開した照合にエラーがあれば null</returns>
    internal LayeredUnionMatches? Kept()
    {
        var rests = match.Layers.ToDictionary(layer => layer, _ => new SyntaxAnnotation());
        var probe = Place(WithRests(Rewritten(match), rests));
        var kept = match with
        {
            Layers =
            [
                .. match.Layers.Where(layer =>
                    !probe.HasErrorsIn(layer.Part)
                    && (probe.Subsumed(rests[layer]) || !ReachesLater(layer))
                ),
            ],
        };
        return kept.Layers.IsEmpty || Place(Rewritten(kept)).HasErrors ? null : kept;
    }

    /// <summary>層を展開した照合</summary>
    /// <param name="layered">展開する層を持つ照合</param>
    /// <returns>code fix の書く照合</returns>
    private SyntaxNode Rewritten(LayeredUnionMatches layered) =>
        UnionMatchRewrite.Of(node, layered, model, cancellationToken);

    /// <summary>構文を外側の照合の位置に置いた試験</summary>
    /// <param name="rewritten">外側の照合の位置に置く構文</param>
    /// <returns>compiler の判定</returns>
    private RewriteProbe Place(SyntaxNode rewritten) =>
        new(compilation, node, rewritten, cancellationToken);

    /// <summary>層ごとの展開の直後に外側の case の全ての値に当たる行を足した照合</summary>
    /// <param name="expanded">全ての層を展開した照合</param>
    /// <param name="rests">層と足す行の印</param>
    /// <returns>内側が全ての値を覆う層の足した行だけに当たる値の残らないエラーの出る照合
    /// 後の行に残る値は元の照合と同じ</returns>
    private SyntaxNode WithRests(
        SyntaxNode expanded,
        Dictionary<LayeredUnionMatch, SyntaxAnnotation> rests
    )
    {
        foreach (var layer in match.Layers)
        {
            var last = expanded.GetAnnotatedNodes(layer.Part).Last();
            var rest = Whole(layer).WithAdditionalAnnotations(rests[layer]);
            expanded = expanded is SwitchExpressionSyntax switchExpression
                ? WithArms(
                    switchExpression,
                    switchExpression.Arms.InsertRange(
                        switchExpression.Arms.IndexOf(arm => arm == last) + 1,
                        [Arm(rest)]
                    )
                )
                : expanded.InsertNodesAfter(last, [Section(rest)]);
        }

        return expanded;
    }

    /// <summary>外側の case の値を層の後の外側の行が扱うかの判定</summary>
    /// <param name="layer">内側が全ての値を覆わない層</param>
    /// <returns>外側の case でない値を先に除いても後の行か default のどれかに当たる値が残れば true</returns>
    private bool ReachesLater(LayeredUnionMatch layer)
    {
        var others = SyntaxFactory.UnaryPattern(Whole(layer));
        var later = new SyntaxAnnotation();
        var rows = Rewritten(match with { Layers = [] }) switch
        {
            SwitchExpressionSyntax switchExpression => WithArms(
                switchExpression,
                [
                    Arm(others),
                    .. switchExpression
                        .Arms.Skip(Position(layer) + 1)
                        .Select(arm =>
                            arm.WithWhenClause(null)
                                .WithPattern(arm.Pattern.WithAdditionalAnnotations(later))
                        ),
                ]
            ),
            SwitchStatementSyntax switchStatement => switchStatement.WithSections(
                SyntaxFactory.List([
                    Section(others),
                    .. switchStatement
                        .Sections.Where(
                            (section, index) =>
                                index > Position(layer)
                                || section.Labels.Any(label => label is DefaultSwitchLabelSyntax)
                        )
                        .Select(section => WithoutConditions(section, later)),
                ])
            ),
            var other => other,
        };
        return !Place(rows).Subsumed(later);
    }

    /// <summary>外側の照合の中の層の行の位置</summary>
    /// <param name="layer">層</param>
    /// <returns>arm か節の番号</returns>
    private int Position(LayeredUnionMatch layer) =>
        node is SwitchExpressionSyntax switchExpression
            ? switchExpression.Arms.IndexOf(arm => arm == layer.Outer)
            : ((SwitchStatementSyntax)node).Sections.IndexOf(section => section == layer.Outer);

    /// <summary>外側の case の全ての値に当たる pattern</summary>
    /// <param name="layer">層</param>
    /// <returns>外側の case 型の pattern</returns>
    private static TypePatternSyntax Whole(LayeredUnionMatch layer) =>
        SyntaxFactory.TypePattern(layer.Pattern.Type);

    /// <summary>when を外してラベルに印を付けた節</summary>
    /// <param name="section">union への照合に移した節</param>
    /// <param name="mark">ラベルに付ける印</param>
    /// <returns>ラベルごとの pattern だけで照合する節</returns>
    private static SwitchSectionSyntax WithoutConditions(
        SwitchSectionSyntax section,
        SyntaxAnnotation mark
    ) =>
        section
            .WithLabels(
                SyntaxFactory.List(
                    section.Labels.Select(label =>
                        (
                            label is CasePatternSwitchLabelSyntax casePattern
                                ? casePattern.WithWhenClause(null)
                                : label
                        ).WithAdditionalAnnotations(mark)
                    )
                )
            )
            .WithStatements([Throw()]);

    /// <summary>arm を comma で区切って並べた switch 式</summary>
    /// <param name="switchExpression">arm を差し替える switch 式</param>
    /// <param name="arms">並べる arm</param>
    /// <returns>arm を差し替えた switch 式</returns>
    private static SwitchExpressionSyntax WithArms(
        SwitchExpressionSyntax switchExpression,
        IEnumerable<SwitchExpressionArmSyntax> arms
    ) => switchExpression.WithArms(ExhaustivenessProbe.SeparatedByCommas([.. arms]));

    /// <summary>例外を投げる arm</summary>
    /// <param name="pattern">arm の pattern</param>
    /// <returns><c>P => throw null</c></returns>
    private static SwitchExpressionArmSyntax Arm(PatternSyntax pattern) =>
        SyntaxFactory.SwitchExpressionArm(
            pattern,
            SyntaxFactory.ThrowExpression(
                SyntaxFactory.LiteralExpression(SyntaxKind.NullLiteralExpression)
            )
        );

    /// <summary>例外を投げる節</summary>
    /// <param name="pattern">節のラベルの pattern</param>
    /// <returns><c>case P: throw null;</c></returns>
    private static SwitchSectionSyntax Section(PatternSyntax pattern) =>
        SyntaxFactory.SwitchSection(
            [
                SyntaxFactory.CasePatternSwitchLabel(
                    pattern,
                    SyntaxFactory.Token(SyntaxKind.ColonToken)
                ),
            ],
            [Throw()]
        );

    /// <summary>例外を投げる文</summary>
    /// <returns><c>throw null;</c></returns>
    private static ThrowStatementSyntax Throw() =>
        SyntaxFactory.ThrowStatement(
            SyntaxFactory.LiteralExpression(SyntaxKind.NullLiteralExpression)
        );
}
