using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TypeModeling.Analyzers.Exhaustiveness;

/// <summary>switch 文の case のラベルを arm に写した switch 式を、同じ位置で compiler に判定させる試験</summary>
/// <remarks>
/// C# は switch 文の網羅を判定しないので、ラベルを arm にした switch 式を文の直前に置き、switch 式と同じ網羅と到達の判定を得る。
/// default のラベルは arm にしない。元の文は残すので、入れ子の switch 文も一度の compile で判定する
/// </remarks>
internal static class StatementProbe
{
    /// <summary>試験用の switch 式を探す annotation の種類</summary>
    private const string ProbeAnnotationKind = "TypeModeling.StatementProbe";

    /// <summary>tree の switch 文ごとに、ラベルを写して arm を足した switch 式での診断</summary>
    /// <param name="compilation">試験の tree に差し替える元の compilation</param>
    /// <param name="tree">switch 文を含む tree</param>
    /// <param name="plans">switch 文ごとに足す pattern</param>
    /// <param name="cancellationToken">解析の cancellation token</param>
    /// <returns>元の switch 文ごとの、試験の switch 式とその範囲の診断</returns>
    internal static ImmutableDictionary<SwitchStatementSyntax, ProbeOutcome> Run(
        ProbeCompilation compilation,
        SyntaxTree tree,
        IReadOnlyDictionary<SwitchStatementSyntax, ImmutableArray<string>> plans,
        CancellationToken cancellationToken)
    {
        if (plans.Count == 0)
            return ImmutableDictionary<SwitchStatementSyntax, ProbeOutcome>.Empty;

        var annotations = new Dictionary<SwitchStatementSyntax, SyntaxAnnotation>();
        var root = tree.GetRoot(cancellationToken).ReplaceNodes(
            plans.Keys,
            (original, rewritten) =>
            {
                var annotation = new SyntaxAnnotation(ProbeAnnotationKind);
                annotations.Add(original, annotation);
                var probe = ProbeExpression(rewritten, plans[original]).WithAdditionalAnnotations(annotation);
                var discard = SyntaxFactory.AssignmentExpression(
                    SyntaxKind.SimpleAssignmentExpression,
                    SyntaxFactory.IdentifierName("_"),
                    probe);
                return SyntaxFactory.Block(SyntaxFactory.ExpressionStatement(discard), rewritten);
            });
        var probeModel = compilation.Replace(tree, root);
        var probeRoot = probeModel.SyntaxTree.GetRoot(cancellationToken);

        var outcomes = ImmutableDictionary.CreateBuilder<SwitchStatementSyntax, ProbeOutcome>();
        foreach (var (original, annotation) in annotations.Select(pair => (pair.Key, pair.Value)))
        {
            var probe = (SwitchExpressionSyntax)probeRoot.GetAnnotatedNodes(annotation).Single();
            var diagnostics = probeModel.GetDiagnostics(probe.Span, cancellationToken);
            outcomes.Add(original, new ProbeOutcome(probe, diagnostics, plans[original].Length));
        }

        return outcomes.ToImmutable();
    }

    /// <summary>arm に写すラベル</summary>
    /// <param name="statement">switch 文</param>
    /// <returns>default を除いた case のラベル。文の中の順に並べ、試験の switch 式の足した arm の後の arm と同じ順になる</returns>
    internal static IEnumerable<SwitchLabelSyntax> Labels(SwitchStatementSyntax statement) =>
        statement.Sections.SelectMany(section => section.Labels).Where(label => label is not DefaultSwitchLabelSyntax);

    /// <summary>ラベルが値に当てる構文</summary>
    /// <param name="label">default でない case のラベル</param>
    /// <returns>pattern のラベルなら pattern、定数のラベルなら定数の式</returns>
    internal static SyntaxNode Matcher(SwitchLabelSyntax label) =>
        label switch
        {
            CasePatternSwitchLabelSyntax pattern => pattern.Pattern,
            CaseSwitchLabelSyntax constant => constant.Value,
            _ => throw new ArgumentException("default のラベルは値に当てる構文を持たない", nameof(label)),
        };

    /// <summary>足す pattern を先頭に、ラベルを写した arm を後に並べた switch 式</summary>
    /// <param name="statement">switch 文</param>
    /// <param name="fillers">足す pattern</param>
    /// <returns>全ての arm が 0 を返す switch 式</returns>
    private static SwitchExpressionSyntax ProbeExpression(SwitchStatementSyntax statement, ImmutableArray<string> fillers)
    {
        // arm だけを取り出すので、仮の switch 式の閉じ括弧は書かない
        var parsed = (SwitchExpressionSyntax)SyntaxFactory.ParseExpression(
            "_ switch { " + string.Join(", ", fillers.Select(filler => filler + " => 0")));
        SwitchExpressionArmSyntax[] arms = [.. parsed.Arms, .. Labels(statement).Select(Arm)];
        return SyntaxFactory.SwitchExpression(
            SyntaxFactory.ParenthesizedExpression(statement.Expression),
            SyntaxFactory.SeparatedList(arms, Enumerable.Repeat(SyntaxFactory.Token(SyntaxKind.CommaToken), arms.Length - 1)));
    }

    /// <summary>ラベルを写した arm</summary>
    /// <param name="label">default でない case のラベル</param>
    /// <returns>ラベルの pattern と when 節を持ち、0 を返す arm</returns>
    private static SwitchExpressionArmSyntax Arm(SwitchLabelSyntax label)
    {
        var zero = SyntaxFactory.LiteralExpression(SyntaxKind.NumericLiteralExpression, SyntaxFactory.Literal(0));
        return label switch
        {
            CasePatternSwitchLabelSyntax pattern => SyntaxFactory.SwitchExpressionArm(pattern.Pattern, pattern.WhenClause, zero),
            _ => SyntaxFactory.SwitchExpressionArm(SyntaxFactory.ConstantPattern((ExpressionSyntax)Matcher(label)), zero),
        };
    }
}
