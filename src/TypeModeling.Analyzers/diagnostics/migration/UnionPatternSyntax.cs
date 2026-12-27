using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>union の照合の書き換えが作る構文</summary>
internal static class UnionPatternSyntax
{
    /// <summary>Value に当てる property pattern</summary>
    /// <param name="pattern">Value に当てる pattern</param>
    /// <returns><c>{ Value: P }</c>
    /// 前後の trivia は pattern のもの</returns>
    internal static RecursivePatternSyntax Wrap(PatternSyntax pattern) =>
        Property(
                type: null,
                UnionTypeSet.ValuePropertyName,
                pattern.WithoutTrivia(),
                designation: null
            )
            .WithTriviaFrom(pattern);

    /// <summary>型の member に pattern を当てる入れ子の pattern</summary>
    /// <param name="type">型</param>
    /// <param name="member">member の名前</param>
    /// <param name="positional">Deconstruct の一つの位置で member を取り出すなら true</param>
    /// <param name="pattern">member に当てる pattern</param>
    /// <param name="designation">型の値を束縛する変数
    /// 束縛しないときの null</param>
    /// <returns><c>T(P) d</c> か <c>T { M: P } d</c></returns>
    internal static RecursivePatternSyntax Nested(
        TypeSyntax type,
        string member,
        bool positional,
        PatternSyntax pattern,
        VariableDesignationSyntax? designation
    ) =>
        positional
            ? SyntaxFactory.RecursivePattern(
                type.WithoutTrivia(),
                SyntaxFactory.PositionalPatternClause(
                    Token(SyntaxKind.OpenParenToken),
                    SyntaxFactory.SingletonSeparatedList(
                        SyntaxFactory.Subpattern(pattern.WithoutTrivia())
                    ),
                    Token(SyntaxKind.CloseParenToken)
                ),
                propertyPatternClause: null,
                designation?.WithoutTrivia().WithLeadingTrivia(SyntaxFactory.Space)
            )
            : Property(
                type.WithoutTrivia().WithTrailingTrivia(SyntaxFactory.Space),
                member,
                pattern.WithoutTrivia(),
                designation
            );

    /// <summary><c>E.Value</c> から Value を外した式</summary>
    /// <param name="subject">照合の対象の Value</param>
    /// <returns>E か member provider への cast の対象
    /// 前後の trivia は <c>E.Value</c> のもの</returns>
    internal static ExpressionSyntax WithoutValue(UnionValueSubject subject) =>
        subject
            .Operand.WithLeadingTrivia(subject.Access.GetLeadingTrivia())
            .WithTrailingTrivia(subject.Access.GetTrailingTrivia());

    /// <summary>行頭の字下げを浅くした構文</summary>
    /// <param name="node">元の tree の構文</param>
    /// <param name="width">浅くする幅</param>
    /// <returns>各行の頭の空白を width だけ縮めた構文</returns>
    internal static TNode Dedent<TNode>(TNode node, int width)
        where TNode : SyntaxNode =>
        width <= 0
            ? node
            : node.ReplaceTrivia(
                node.DescendantTrivia()
                    .Where(trivia =>
                        trivia.IsKind(SyntaxKind.WhitespaceTrivia)
                        && Column(trivia.SpanStart, node) == 0
                    ),
                (trivia, _) =>
                    SyntaxFactory.Whitespace(
                        trivia.ToString().Substring(System.Math.Min(width, trivia.Span.Length))
                    )
            );

    /// <summary>構文の行の中の始まりの桁</summary>
    /// <param name="node">元の tree の構文</param>
    /// <returns>行頭からの文字数
    /// 同じ行の前の comment があるときのその始まりの桁</returns>
    internal static int Column(SyntaxNode node)
    {
        var start = node.SyntaxTree.GetLineSpan(node.Span).StartLinePosition;
        return node.GetLeadingTrivia()
            .Where(trivia => trivia.IsKind(SyntaxKind.MultiLineCommentTrivia))
            .Select(trivia => node.SyntaxTree.GetLineSpan(trivia.Span).StartLinePosition)
            .Where(comment => comment.Line == start.Line)
            .Append(start)
            .First()
            .Character;
    }

    /// <summary>位置の行の中の桁</summary>
    /// <param name="position">元の tree の位置</param>
    /// <param name="node">位置を含む元の tree の構文</param>
    /// <returns>行頭からの文字数</returns>
    private static int Column(int position, SyntaxNode node) =>
        node
            .SyntaxTree.GetLineSpan(new Microsoft.CodeAnalysis.Text.TextSpan(position, 0))
            .StartLinePosition.Character;

    /// <summary>型の member に pattern を当てる property pattern</summary>
    /// <param name="type">型
    /// 型を書かないときの null</param>
    /// <param name="member">member の名前</param>
    /// <param name="pattern">member に当てる pattern</param>
    /// <param name="designation">値を束縛する変数
    /// 束縛しないときの null</param>
    /// <returns><c>T { M: P } d</c></returns>
    /// <remarks>token の elastic でない trivia
    /// code action の整形が一行の pattern を崩さないための形</remarks>
    private static RecursivePatternSyntax Property(
        TypeSyntax? type,
        string member,
        PatternSyntax pattern,
        VariableDesignationSyntax? designation
    ) =>
        SyntaxFactory.RecursivePattern(
            type,
            positionalPatternClause: null,
            SyntaxFactory.PropertyPatternClause(
                Token(SyntaxKind.OpenBraceToken).WithTrailingTrivia(SyntaxFactory.Space),
                SyntaxFactory.SingletonSeparatedList(
                    SyntaxFactory.Subpattern(
                        SyntaxFactory.NameColon(
                            SyntaxFactory.IdentifierName(
                                SyntaxFactory.Identifier(
                                    SyntaxFactory.TriviaList(),
                                    member,
                                    SyntaxFactory.TriviaList()
                                )
                            ),
                            Token(SyntaxKind.ColonToken).WithTrailingTrivia(SyntaxFactory.Space)
                        ),
                        pattern
                    )
                ),
                Token(SyntaxKind.CloseBraceToken).WithLeadingTrivia(SyntaxFactory.Space)
            ),
            designation?.WithoutTrivia().WithLeadingTrivia(SyntaxFactory.Space)
        );

    /// <summary>elastic でない空の trivia を持つ token</summary>
    /// <param name="kind">token の種類</param>
    /// <returns>前後に trivia の無い token</returns>
    private static SyntaxToken Token(SyntaxKind kind) =>
        SyntaxFactory.Token(SyntaxFactory.TriviaList(), kind, SyntaxFactory.TriviaList());
}
