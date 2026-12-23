using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using TypeModeling.CodeFixes.Migration;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace TypeModeling.CodeFixes.Derivation;

/// <summary>一つの文書での [Equatable] の class から record への書き換えの計画</summary>
/// <remarks>書き換える前の構文木の位置
/// 利用を書き換えた後の宣言の member の位置での record への書き換え</remarks>
internal sealed class EquatableDocumentPlan
{
    /// <summary>with 式にする With の method の呼び出しの範囲と書き換える property の名前</summary>
    internal Dictionary<TextSpan, string> Withs { get; } = [];

    /// <summary>property を指す cref にする With の method を指す cref の名前の開始位置と property の名前</summary>
    internal Dictionary<int, string> Crefs { get; } = [];

    /// <summary>位置引数の名前にするコンストラクタの名前付きの引数の名前の開始位置と新しい名前</summary>
    internal Dictionary<int, string> Arguments { get; } = [];

    /// <summary>record にする class の宣言の範囲と書き換えの部分
    /// この文書に無いときの null</summary>
    internal (TextSpan Span, EquatableRecordParts Parts)? Declaration { get; set; }

    /// <summary>計画の適用</summary>
    /// <param name="root">書き換える前の構文木の根</param>
    /// <returns>書き換えた構文木の根</returns>
    internal SyntaxNode Apply(SyntaxNode root)
    {
        var withs = Withs.ToDictionary(
            entry => (SyntaxNode)MigrationSyntax.Find<InvocationExpressionSyntax>(root, entry.Key),
            entry => entry.Value
        );
        var crefs = Crefs.ToDictionary(
            entry =>
                (SyntaxNode)
                    root.FindToken(entry.Key, findInsideTrivia: true)
                        .Parent!.AncestorsAndSelf()
                        .OfType<NameMemberCrefSyntax>()
                        .First(),
            entry => entry.Value
        );
        var nodes = withs.Keys.Concat(crefs.Keys).ToList();
        if (Declaration is { } declaration)
            nodes.Add(MigrationSyntax.Find<ClassDeclarationSyntax>(root, declaration.Span));

        var tokens = Arguments.ToDictionary(
            entry => root.FindToken(entry.Key),
            entry => entry.Value
        );
        return root.ReplaceSyntax(
            nodes,
            (original, rewritten) =>
                original switch
                {
                    _ when withs.TryGetValue(original, out var property) => With(
                        (InvocationExpressionSyntax)original,
                        (InvocationExpressionSyntax)rewritten,
                        property
                    ),
                    _ when crefs.TryGetValue(original, out var property) => NameMemberCref(
                            IdentifierName(property)
                        )
                        .WithTriviaFrom(rewritten),
                    _ => Declaration!.Value.Parts.Record((ClassDeclarationSyntax)rewritten),
                },
            tokens.Keys,
            (original, rewritten) =>
                Identifier(rewritten.LeadingTrivia, tokens[original], rewritten.TrailingTrivia),
            [],
            (_, rewritten) => rewritten
        );
    }

    /// <summary>With の method の呼び出しを with 式にした式</summary>
    /// <param name="original">書き換える前の呼び出し</param>
    /// <param name="rewritten">引数と受け手を書き換えた呼び出し</param>
    /// <param name="property">書き換える property の名前</param>
    /// <returns>受け手の with 式
    /// 式の文のときの破棄への代入
    /// 優先順位で必要なときの括弧での包み</returns>
    private static ExpressionSyntax With(
        InvocationExpressionSyntax original,
        InvocationExpressionSyntax rewritten,
        string property
    )
    {
        ExpressionSyntax receiver = rewritten.Expression is MemberAccessExpressionSyntax access
            ? access.Expression.WithoutTrivia()
            : ThisExpression();
        var value = rewritten.ArgumentList.Arguments[0].Expression.WithoutTrivia();
        var copy = WithExpression(
            receiver.WithTrailingTrivia(Space),
            Token(TriviaList(), SyntaxKind.WithKeyword, TriviaList(Space)),
            InitializerExpression(
                SyntaxKind.WithInitializerExpression,
                Token(TriviaList(), SyntaxKind.OpenBraceToken, TriviaList(Space)),
                SingletonSeparatedList<ExpressionSyntax>(
                    AssignmentExpression(
                        SyntaxKind.SimpleAssignmentExpression,
                        IdentifierName(property).WithTrailingTrivia(Space),
                        Token(TriviaList(), SyntaxKind.EqualsToken, TriviaList(Space)),
                        value.WithTrailingTrivia(Space)
                    )
                ),
                Token(SyntaxKind.CloseBraceToken)
            )
        );
        ExpressionSyntax replaced = original.Parent switch
        {
            ExpressionStatementSyntax => AssignmentExpression(
                SyntaxKind.SimpleAssignmentExpression,
                IdentifierName("_").WithTrailingTrivia(Space),
                Token(TriviaList(), SyntaxKind.EqualsToken, TriviaList(Space)),
                copy
            ),
            _ when Parenthesized(original) => ParenthesizedExpression(copy),
            _ => copy,
        };
        return replaced.WithTriviaFrom(rewritten);
    }

    /// <summary>with 式を括弧で包む位置かの判定</summary>
    /// <param name="original">書き換える前の呼び出し</param>
    /// <returns>式の全体を受け取る位置でなければ true</returns>
    private static bool Parenthesized(InvocationExpressionSyntax original) =>
        original.Parent switch
        {
            ArgumentSyntax
            or EqualsValueClauseSyntax
            or ArrowExpressionClauseSyntax
            or ReturnStatementSyntax
            or ParenthesizedExpressionSyntax
            or InitializerExpressionSyntax
            or YieldStatementSyntax
            or SwitchExpressionArmSyntax
            or LambdaExpressionSyntax => false,
            AssignmentExpressionSyntax assignment => assignment.Right != original,
            ConditionalExpressionSyntax conditional => conditional.Condition == original,
            _ => true,
        };
}
