using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Exhaustiveness;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>union の Value への照合</summary>
/// <param name="Access">照合の対象の <c>E.Value</c></param>
/// <param name="Union">E の型の union</param>
internal sealed record UnionValueMatch(MemberAccessExpressionSyntax Access, INamedTypeSymbol Union);

/// <summary>C# 15 の union への照合に書き換えられる、union の Value への照合の判定</summary>
/// <remarks>移行の analyzer と code fix が同じ判定を使う</remarks>
internal static class UnionValueMatching
{
    /// <summary>switch 式、switch 文、is の pattern か型の演算子が Value を照合する union</summary>
    /// <param name="node">照合の構文</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>
    /// 対象が union 型の式の <c>E.Value</c> なら照合。
    /// goto case を含む switch 文、case 型と互換でない型を確かめる pattern を持つもの、それ以外は null
    /// </returns>
    internal static UnionValueMatch? Of(SyntaxNode node, SemanticModel model, CancellationToken cancellationToken) =>
        Governing(node) is MemberAccessExpressionSyntax access &&
        !(node is SwitchStatementSyntax statement && HasGotoCase(statement)) &&
        UnionOfAccess(access, model, cancellationToken) is { } union &&
        new UnionCasePatterns(model, union).Expressible(node)
            ? new UnionValueMatch(access, union)
            : null;

    /// <summary>式が参照する union の Value の union</summary>
    /// <param name="expression">判定する式</param>
    /// <param name="model">式の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>式が union 型の値の <c>E.Value</c> なら、その union。<c>E?.Value</c>、member provider の Value、それ以外は null</returns>
    internal static INamedTypeSymbol? UnionOfAccess(ExpressionSyntax expression, SemanticModel model, CancellationToken cancellationToken) =>
        expression is MemberAccessExpressionSyntax
        {
            RawKind: (int)SyntaxKind.SimpleMemberAccessExpression,
            Name.Identifier.ValueText: UnionTypeSet.ValuePropertyName,
        } access &&
        model.GetOperation(access, cancellationToken) is IPropertyReferenceOperation { Instance.Type: { } receiver } reference &&
        PositionCollector.UnionOfValue(reference) is { } union &&
        SymbolEqualityComparer.Default.Equals(receiver, union)
            ? union
            : null;

    /// <summary>switch 文の節が goto case か goto default を含むかの判定</summary>
    /// <param name="statement">switch 文</param>
    /// <returns>どこかの節が goto case か goto default を含めば true</returns>
    internal static bool HasGoto(SwitchStatementSyntax statement) =>
        statement.Sections.SelectMany(section => section.Statements).SelectMany(body => body.DescendantNodesAndSelf())
            .Any(node => node.IsKind(SyntaxKind.GotoCaseStatement) || node.IsKind(SyntaxKind.GotoDefaultStatement));

    /// <summary>照合の構文の、照合の対象の式</summary>
    /// <param name="node">照合の構文</param>
    /// <returns>switch 式と switch 文の対象、is の左辺。それ以外は null</returns>
    private static ExpressionSyntax? Governing(SyntaxNode node) =>
        node switch
        {
            SwitchExpressionSyntax switchExpression => switchExpression.GoverningExpression,
            SwitchStatementSyntax switchStatement => switchStatement.Expression,
            IsPatternExpressionSyntax isPattern => isPattern.Expression,
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.IsExpression } isType => isType.Left,
            _ => null,
        };

    /// <summary>switch 文の節が goto case を含むかの判定</summary>
    /// <param name="statement">switch 文</param>
    /// <returns>どこかの節が goto case を含めば true。case のラベルを書き換えると飛び先が変わる</returns>
    private static bool HasGotoCase(SwitchStatementSyntax statement) =>
        statement.Sections.SelectMany(section => section.Statements).SelectMany(body => body.DescendantNodesAndSelf())
            .Any(node => node.IsKind(SyntaxKind.GotoCaseStatement));
}
