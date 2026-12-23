using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Exhaustiveness;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>照合の対象の union の Value</summary>
/// <param name="Access">照合の対象か対象の組の要素の <c>E.Value</c></param>
/// <param name="Operand">Value を外した照合の対象の union 型の式
/// E か member provider への cast <c>((U.IUnionMembers)u).Value</c> の u</param>
/// <param name="Union">Operand の型の union</param>
/// <param name="Position">組の要素なら要素の位置
/// 照合の対象そのものなら null</param>
public sealed record UnionValueSubject(
    MemberAccessExpressionSyntax Access,
    ExpressionSyntax Operand,
    INamedTypeSymbol Union,
    int? Position
);

/// <summary>union の Value への照合</summary>
/// <param name="Subjects">照合の対象の Value
/// 組の要素なら位置の順</param>
public sealed record UnionValueMatch(ImmutableArray<UnionValueSubject> Subjects)
{
    /// <summary>診断の位置にする最初の Value</summary>
    public MemberAccessExpressionSyntax Access => Subjects[0].Access;

    /// <summary>診断が名前を挙げる最初の Value の union</summary>
    public INamedTypeSymbol Union => Subjects[0].Union;

    /// <summary>照合の対象そのものが Value かの判定</summary>
    public bool Direct => Subjects[0].Position is null;
}

/// <summary>C# 15 の union への照合に書き換えられる union の Value への照合の判定</summary>
/// <remarks>移行の analyzer と code fix の共通の判定</remarks>
public static class UnionValueMatching
{
    /// <summary>switch 式・switch 文・is の pattern か型の演算子が Value を照合する union</summary>
    /// <param name="node">照合の構文</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>
    /// 対象が union 型の式の <c>E.Value</c> か <c>E.Value</c> を要素に持つ組なら照合
    /// goto case を含む switch 文か case 型と互換でない型を確かめる pattern を持つものなら null
    /// 組の要素を位置で照合しない pattern を持つものとそれ以外も null
    /// </returns>
    public static UnionValueMatch? Of(
        SyntaxNode node,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        if (node is SwitchStatementSyntax statement && HasGotoCase(statement))
            return null;

        switch (Governing(node))
        {
            case MemberAccessExpressionSyntax access
                when Subject(access, null, model, cancellationToken) is { } subject:
                return new UnionCasePatterns(model, subject.Union).Expressible(node)
                    ? new UnionValueMatch([subject])
                    : null;
            case TupleExpressionSyntax tuple:
                var subjects = Elements(tuple, model, cancellationToken);
                return
                    !subjects.IsEmpty
                    && new TupleElementPatterns(model, tuple.Arguments.Count, subjects).Expressible(
                        node
                    )
                    ? new UnionValueMatch(subjects)
                    : null;
            default:
                return null;
        }
    }

    /// <summary>診断の位置の Value を照合する構文</summary>
    /// <param name="access">診断の位置の <c>E.Value</c></param>
    /// <returns>組の要素なら組を対象にする構文
    /// 他は Value を対象にする構文</returns>
    public static SyntaxNode? Matching(MemberAccessExpressionSyntax access) =>
        access.Parent is ArgumentSyntax { Parent: TupleExpressionSyntax tuple }
            ? tuple.Parent
            : access.Parent;

    /// <summary>式が参照する union の Value の union</summary>
    /// <param name="expression">判定する式</param>
    /// <param name="model">式の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>式が union 型の値の <c>E.Value</c> か member provider への cast の Value ならその union
    /// <c>E?.Value</c> とそれ以外は null</returns>
    internal static INamedTypeSymbol? UnionOfAccess(
        ExpressionSyntax expression,
        SemanticModel model,
        CancellationToken cancellationToken
    ) => Subject(expression, null, model, cancellationToken)?.Union;

    /// <summary>switch 文の節が goto case か goto default を含むかの判定</summary>
    /// <param name="statement">switch 文</param>
    /// <returns>どこかの節が goto case か goto default を含めば true</returns>
    internal static bool HasGoto(SwitchStatementSyntax statement) =>
        statement
            .Sections.SelectMany(section => section.Statements)
            .SelectMany(body => body.DescendantNodesAndSelf())
            .Any(node =>
                node.IsKind(SyntaxKind.GotoCaseStatement)
                || node.IsKind(SyntaxKind.GotoDefaultStatement)
            );

    /// <summary>組の要素の union の Value</summary>
    /// <param name="tuple">照合の対象の組</param>
    /// <param name="model">組の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>union 型の式の <c>E.Value</c> の要素
    /// 位置の順</returns>
    private static ImmutableArray<UnionValueSubject> Elements(
        TupleExpressionSyntax tuple,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        var subjects = new List<UnionValueSubject>();
        for (var position = 0; position < tuple.Arguments.Count; position++)
        {
            if (
                Subject(tuple.Arguments[position].Expression, position, model, cancellationToken) is
                { } subject
            )
                subjects.Add(subject);
        }

        return [.. subjects];
    }

    /// <summary>式が参照する union の Value</summary>
    /// <param name="expression">判定する式</param>
    /// <param name="position">組の要素なら要素の位置</param>
    /// <param name="model">式の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>union 型の値の <c>E.Value</c> か member provider への暗黙の変換の cast の <c>((U.IUnionMembers)u).Value</c>
    /// <c>E?.Value</c> とそれ以外は null</returns>
    private static UnionValueSubject? Subject(
        ExpressionSyntax expression,
        int? position,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        if (
            expression
                is not MemberAccessExpressionSyntax
                {
                    RawKind: (int)SyntaxKind.SimpleMemberAccessExpression,
                    Name.Identifier.ValueText: UnionTypeSet.ValuePropertyName,
                } access
            || model.GetOperation(access, cancellationToken)
                is not IPropertyReferenceOperation
                {
                    Instance: { Type: { } receiver } instance
                } reference
            || PositionCollector.UnionOfValue(reference) is not { } union
        )
            return null;

        if (SymbolEqualityComparer.Default.Equals(receiver, union))
            return new UnionValueSubject(access, access.Expression, union, position);

        return ProviderCastOperand(access.Expression, instance, union) is { } operand
            ? new UnionValueSubject(access, operand, union, position)
            : null;
    }

    /// <summary>member provider への cast の対象の union 型の式</summary>
    /// <param name="receiver">Value の左の式</param>
    /// <param name="instance">Value の左の operation</param>
    /// <param name="union">Value の union</param>
    /// <returns>左が union 型の式から member provider への暗黙の変換を書いた cast ならその対象
    /// 理由: 対象の union への照合と同じ Value の照合
    /// それ以外は null</returns>
    private static ExpressionSyntax? ProviderCastOperand(
        ExpressionSyntax receiver,
        IOperation instance,
        INamedTypeSymbol union
    )
    {
        while (receiver is ParenthesizedExpressionSyntax parenthesized)
            receiver = parenthesized.Expression;

        return
            receiver is CastExpressionSyntax cast
            && instance
                is IConversionOperation
                {
                    IsImplicit: false,
                    Conversion.IsImplicit: true,
                    Operand.Type: { } operand,
                    Type: { } provider
                }
            && SymbolEqualityComparer.Default.Equals(operand, union)
            && SymbolEqualityComparer.Default.Equals(provider, UnionTypeSet.MemberProvider(union))
            ? cast.Expression
            : null;
    }

    /// <summary>照合の構文の照合の対象の式</summary>
    /// <param name="node">照合の構文</param>
    /// <returns>switch 式と switch 文の対象と is の左辺
    /// それ以外は null</returns>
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
    /// <returns>どこかの節が goto case を含めば true
    /// 理由: case のラベルの書き換えによる飛び先の変化</returns>
    private static bool HasGotoCase(SwitchStatementSyntax statement) =>
        statement
            .Sections.SelectMany(section => section.Statements)
            .SelectMany(body => body.DescendantNodesAndSelf())
            .Any(node => node.IsKind(SyntaxKind.GotoCaseStatement));
}
