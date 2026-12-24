using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace TypeModeling.CodeFixes.Union;

/// <summary>生成した HasValue と TryGetValue の利用の一つの is の式としての書き方</summary>
internal static class UnionReadPattern
{
    /// <summary>利用を is の照合にする変更</summary>
    /// <param name="read">利用の式</param>
    /// <param name="name">利用の member の名前</param>
    /// <param name="head">名前の位置に置く is まで</param>
    /// <param name="pattern">照合する型か null</param>
    /// <param name="designation">空白で始まる変数の名前か空</param>
    /// <returns>否定の演算子の削除・要る括弧の追加・利用の置換の変更</returns>
    internal static IEnumerable<TextChange> Changes(
        ExpressionSyntax read,
        IdentifierNameSyntax name,
        string head,
        string pattern,
        string designation
    )
    {
        var negation = read.Parent
            is PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalNotExpression } not
            ? not
            : null;
        var start =
            head[0] == ' '
                ? ((MemberAccessExpressionSyntax)name.Parent!).Expression.Span.End
                : name.SpanStart;
        var matchesNull = pattern == "null";
        var inversion = (negation is null) == matchesNull ? "not " : string.Empty;
        var (open, close) = NeedsParentheses(
            negation ?? read,
            designation.Length == 0 && !matchesNull
        )
            ? ("(", ")")
            : (string.Empty, string.Empty);
        var text = head + inversion + pattern + designation + close;
        var opening = negation is null
            ? new TextChange(new TextSpan(read.SpanStart, 0), open)
            : new TextChange(negation.OperatorToken.Span, open);
        return opening.Span.End == start && opening.Span.IsEmpty
            ? [new TextChange(TextSpan.FromBounds(start, read.Span.End), open + text)]
            : [opening, new TextChange(TextSpan.FromBounds(start, read.Span.End), text)];
    }

    /// <summary>is の式を括弧で囲む要否の判定</summary>
    /// <param name="replaced">is の式に置き換わる式</param>
    /// <param name="endsWithType">is の式が型で終わるか</param>
    /// <returns>is 以上に強く結ぶ演算子の中か型で終わる条件演算子の条件なら true</returns>
    private static bool NeedsParentheses(ExpressionSyntax replaced, bool endsWithType) =>
        replaced.Parent switch
        {
            BinaryExpressionSyntax binary => binary.Kind()
                is not (SyntaxKind.LogicalAndExpression or SyntaxKind.LogicalOrExpression),
            ConditionalExpressionSyntax conditional => endsWithType
                && conditional.Condition == replaced,
            PrefixUnaryExpressionSyntax
            or PostfixUnaryExpressionSyntax
            or MemberAccessExpressionSyntax
            or ConditionalAccessExpressionSyntax
            or CastExpressionSyntax
            or IsPatternExpressionSyntax
            or SwitchExpressionSyntax => true,
            _ => false,
        };
}
