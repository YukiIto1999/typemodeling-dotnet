using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>照合の対象の union の Value</summary>
/// <param name="Access">照合の対象か対象の組の要素の <c>E.Value</c> か union の中の <c>Value</c></param>
/// <param name="Operand">Value を外した照合の対象の union 型の式
/// E か union の中の <c>Value</c> の this か member provider への cast <c>((U.IUnionMembers)u).Value</c> の u
/// C# 15 の union への照合での Access そのもの</param>
/// <param name="Union">Operand の型の union</param>
/// <param name="Position">組の要素なら要素の位置
/// 照合の対象そのものなら null</param>
public sealed record UnionValueSubject(
    ExpressionSyntax Access,
    ExpressionSyntax Operand,
    INamedTypeSymbol Union,
    int? Position
)
{
    /// <summary>対象が Value でなく union の値そのものの C# 15 の照合かの判定</summary>
    public bool MatchesUnion => Access == Operand;
}

/// <summary>union の Value への照合</summary>
/// <param name="Subjects">照合の対象の Value
/// 組の要素なら位置の順</param>
public sealed record UnionValueMatch(ImmutableArray<UnionValueSubject> Subjects)
{
    /// <summary>診断の位置にする最初の Value</summary>
    public ExpressionSyntax Access => Subjects[0].Access;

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
    /// goto case を含む switch 文か組の要素を位置で照合しない pattern を持つものなら null
    /// 式木の中のものとそれ以外も null
    /// </returns>
    /// <remarks>書き換えた照合のエラーの有無は含まない判定
    /// 理由: 診断を受け取った code fix での試験の compile の省略</remarks>
    public static UnionValueMatch? Of(
        SyntaxNode node,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        if (
            node is SwitchStatementSyntax statement && HasGotoCase(statement)
            || node is BinaryExpressionSyntax && InExpressionTree(node, model, cancellationToken)
        )
            return null;

        if (Governing(node) is TupleExpressionSyntax tuple)
        {
            var subjects = Elements(tuple, model, cancellationToken);
            return !subjects.IsEmpty && TupleElementPatterns.Positional(node, tuple.Arguments.Count)
                ? new UnionValueMatch(subjects)
                : null;
        }

        return
            Governing(node) is { } governing
            && UnionValueSubjects.Of(governing, null, model, cancellationToken) is { } subject
            ? new UnionValueMatch([subject])
            : null;
    }

    /// <summary>診断の位置の式を照合する構文</summary>
    /// <param name="root">文書の root</param>
    /// <param name="span">照合の対象か対象の組の要素の位置</param>
    /// <returns>その式か式を要素に持つ組を対象にする構文
    /// 無ければ null</returns>
    public static SyntaxNode? At(SyntaxNode root, TextSpan span) =>
        root.FindNode(span, getInnermostNodeForTie: true)
            .AncestorsAndSelf()
            .FirstOrDefault(node =>
                Governing(node) is { } governing
                && (
                    governing.Span == span
                    || (
                        governing is TupleExpressionSyntax tuple
                        && tuple.Arguments.Any(argument => argument.Expression.Span == span)
                    )
                )
            );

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
                UnionValueSubjects.Of(
                    tuple.Arguments[position].Expression,
                    position,
                    model,
                    cancellationToken
                ) is
                { } subject
            )
                subjects.Add(subject);
        }

        return [.. subjects];
    }

    /// <summary>構文が式木になるラムダ式の中かの判定</summary>
    /// <param name="node">照合の構文</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>式木への変換を持つラムダ式か query の式の中なら true
    /// 理由: 式木に書けない union への照合</returns>
    private static bool InExpressionTree(
        SyntaxNode node,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        for (
            var operation = model.GetOperation(node, cancellationToken);
            operation is not null;
            operation = operation.Parent
        )
        {
            if (operation is IAnonymousFunctionOperation { Parent: IConversionOperation })
                return true;
        }

        return false;
    }

    /// <summary>照合の構文の照合の対象の式</summary>
    /// <param name="node">照合の構文</param>
    /// <returns>switch 式と switch 文の対象と is の左辺
    /// それ以外は null</returns>
    internal static ExpressionSyntax? Governing(SyntaxNode node) =>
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
    internal static bool HasGotoCase(SwitchStatementSyntax statement) =>
        statement
            .Sections.SelectMany(section => section.Statements)
            .SelectMany(body => body.DescendantNodesAndSelf())
            .Any(node => node.IsKind(SyntaxKind.GotoCaseStatement));
}
