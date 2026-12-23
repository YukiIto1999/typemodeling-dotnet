using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TypeModeling.Analyzers.Exhaustiveness;

/// <summary>switch 文の case のラベルを arm に写した switch 式の同じ位置での compiler の判定の試験</summary>
/// <remarks>
/// ラベルを arm にした switch 式の文の直前への配置による switch 式と同じ網羅と到達の判定
/// 理由: C# の switch 文の網羅の判定の欠如
/// default のラベルの arm からの除外
/// 元の文の保持による入れ子の switch 文の一度の compile での判定
/// </remarks>
public static class StatementProbe
{
    /// <summary>試験用の switch 式を探す annotation の種類</summary>
    private const string ProbeAnnotationKind = "TypeModeling.StatementProbe";

    /// <summary>tree の switch 文ごとのラベルを写して arm を足した switch 式での診断</summary>
    /// <param name="compilation">試験の tree に差し替える元の compilation</param>
    /// <param name="tree">switch 文を含む tree</param>
    /// <param name="plans">switch 文ごとに足す pattern と null にだけ当たるものへ書き換える部分 pattern</param>
    /// <param name="cancellationToken">解析の cancellation token</param>
    /// <returns>元の switch 文ごとの試験の switch 式とその範囲の診断</returns>
    public static ImmutableDictionary<SwitchStatementSyntax, ProbeOutcome> Run(
        ProbeCompilation compilation,
        SyntaxTree tree,
        IReadOnlyDictionary<SwitchStatementSyntax, FillerPlan> plans,
        CancellationToken cancellationToken
    )
    {
        if (plans.Count == 0)
            return ImmutableDictionary<SwitchStatementSyntax, ProbeOutcome>.Empty;

        var annotations = new Dictionary<SwitchStatementSyntax, SyntaxAnnotation>();
        var root = tree.GetRoot(cancellationToken)
            .ReplaceNodes(
                plans.Keys.Concat(plans.Values.SelectMany(plan => plan.Opened)),
                (original, rewritten) =>
                {
                    if (
                        original is not SwitchStatementSyntax statement
                        || !plans.TryGetValue(statement, out var plan)
                    )
                        return OpenedCases.Neutralize(rewritten);

                    var annotation = new SyntaxAnnotation(ProbeAnnotationKind);
                    annotations.Add(statement, annotation);
                    var probe = ProbeExpression((SwitchStatementSyntax)rewritten, plan)
                        .WithAdditionalAnnotations(annotation);
                    var discard = SyntaxFactory.AssignmentExpression(
                        SyntaxKind.SimpleAssignmentExpression,
                        SyntaxFactory.IdentifierName("_"),
                        probe
                    );
                    return SyntaxFactory.Block(
                        SyntaxFactory.ExpressionStatement(discard),
                        (StatementSyntax)rewritten
                    );
                }
            );
        var probeModel = compilation.Replace(tree, root);
        var probeRoot = probeModel.SyntaxTree.GetRoot(cancellationToken);

        var outcomes = ImmutableDictionary.CreateBuilder<SwitchStatementSyntax, ProbeOutcome>();
        foreach (var (original, annotation) in annotations.Select(pair => (pair.Key, pair.Value)))
        {
            var probe = (SwitchExpressionSyntax)probeRoot.GetAnnotatedNodes(annotation).Single();
            var diagnostics = probeModel.GetDiagnostics(probe.Span, cancellationToken);
            var plan = plans[original];
            outcomes.Add(
                original,
                new ProbeOutcome(probe, diagnostics, plan.Leading.Length, plan.Trailing.Length)
            );
        }

        return outcomes.ToImmutable();
    }

    /// <summary>arm に写すラベル</summary>
    /// <param name="statement">switch 文</param>
    /// <returns>default を除いた case のラベル
    /// 文の中の順の並び
    /// 試験の switch 式の足した arm の後の arm と同じ順</returns>
    public static IEnumerable<SwitchLabelSyntax> Labels(SwitchStatementSyntax statement) =>
        statement
            .Sections.SelectMany(section => section.Labels)
            .Where(label => label is not DefaultSwitchLabelSyntax);

    /// <summary>ラベルが値に当てる構文</summary>
    /// <param name="label">default でない case のラベル</param>
    /// <returns>pattern のラベルなら pattern・定数のラベルなら定数の式</returns>
    internal static SyntaxNode Matcher(SwitchLabelSyntax label) =>
        label switch
        {
            CasePatternSwitchLabelSyntax pattern => pattern.Pattern,
            CaseSwitchLabelSyntax constant => constant.Value,
            _ => throw new ArgumentException(
                "default のラベルは値に当てる構文を持たない",
                nameof(label)
            ),
        };

    /// <summary>ラベルを写した arm を足す pattern の arm で挟んで並べた switch 式</summary>
    /// <param name="statement">switch 文</param>
    /// <param name="plan">足す pattern</param>
    /// <returns>全ての arm が 0 を返す switch 式</returns>
    private static SwitchExpressionSyntax ProbeExpression(
        SwitchStatementSyntax statement,
        FillerPlan plan
    )
    {
        const string body = "0";
        return SyntaxFactory.SwitchExpression(
            SyntaxFactory.ParenthesizedExpression(statement.Expression),
            ExhaustivenessProbe.SeparatedByCommas([
                .. ExhaustivenessProbe.Arms(plan.Leading, body),
                .. Labels(statement).Select(Arm),
                .. ExhaustivenessProbe.Arms(plan.Trailing, body),
            ])
        );
    }

    /// <summary>ラベルを写した arm</summary>
    /// <param name="label">default でない case のラベル</param>
    /// <returns>ラベルの pattern と when 節を持ち 0 を返す arm</returns>
    private static SwitchExpressionArmSyntax Arm(SwitchLabelSyntax label)
    {
        var zero = SyntaxFactory.LiteralExpression(
            SyntaxKind.NumericLiteralExpression,
            SyntaxFactory.Literal(0)
        );
        return label switch
        {
            CasePatternSwitchLabelSyntax pattern => SyntaxFactory.SwitchExpressionArm(
                pattern.Pattern,
                pattern.WhenClause,
                zero
            ),
            _ => SyntaxFactory.SwitchExpressionArm(
                SyntaxFactory.ConstantPattern((ExpressionSyntax)Matcher(label)),
                zero
            ),
        };
    }
}
