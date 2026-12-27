using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>展開で捨てる構文の comment と行の終わりの引き継ぎ</summary>
internal sealed partial class NestedUnionExpansion
{
    /// <summary>展開した最初の arm か節の前の trivia</summary>
    /// <param name="outer">元の tree の層の arm か節</param>
    /// <param name="open">内側の switch の開き括弧</param>
    /// <param name="close">内側の switch の閉じ括弧</param>
    /// <param name="rest">他に捨てる trivia</param>
    /// <returns>層の前の trivia の後ろに捨てる comment を元の順に並べたもの
    /// 一行の comment の後ろは改行と層の字下げ</returns>
    private static SyntaxTriviaList Leading(
        SyntaxNode outer,
        SyntaxToken open,
        SyntaxToken close,
        IEnumerable<SyntaxTrivia> rest
    )
    {
        var leading = outer.GetLeadingTrivia();
        var indent = leading.Where(trivia => trivia.IsKind(SyntaxKind.WhitespaceTrivia)).Take(1);
        var dropped = outer
            .DescendantTrivia()
            .Where(trivia =>
                trivia.SpanStart > outer.SpanStart
                && trivia.SpanStart < outer.Span.End
                && (
                    trivia.SpanStart < open.FullSpan.End || trivia.SpanStart >= close.FullSpan.Start
                )
            )
            .Concat(rest)
            .ToList();
        var comments = new List<SyntaxTrivia>();
        for (var index = 0; index < dropped.Count; index++)
        {
            if (dropped[index].IsKind(SyntaxKind.MultiLineCommentTrivia))
            {
                comments.Add(dropped[index]);
                comments.Add(SyntaxFactory.Space);
            }
            else if (dropped[index].IsKind(SyntaxKind.SingleLineCommentTrivia))
            {
                comments.Add(dropped[index]);
                comments.Add(dropped[index + 1]);
                comments.AddRange(indent);
            }
        }

        return leading.AddRange(comments);
    }

    /// <summary>展開した最後の arm の comma の前の trivia</summary>
    /// <param name="inner">内側の最後の arm の comma
    /// 無いときの既定値</param>
    /// <param name="arm">元の tree の層の arm</param>
    /// <param name="separator">層の arm の後ろの comma
    /// 無いときの既定値</param>
    /// <returns>comma の前の行の comment か前処理の指示とその前後の空白
    /// どちらも無ければ空</returns>
    private static SyntaxTriviaList BeforeComma(
        SyntaxToken inner,
        SyntaxNode arm,
        SyntaxToken separator
    )
    {
        var trivia = inner.LeadingTrivia;
        if (!separator.IsKind(SyntaxKind.None))
            trivia = trivia.AddRange(arm.GetTrailingTrivia()).AddRange(separator.LeadingTrivia);

        return trivia.All(item =>
            item.IsKind(SyntaxKind.WhitespaceTrivia) || item.IsKind(SyntaxKind.EndOfLineTrivia)
        )
            ? []
            : trivia;
    }

    /// <summary>展開した最後の arm か節の後ろの trivia</summary>
    /// <param name="inner">内側の最後の arm か節の後ろの trivia</param>
    /// <param name="outer">層の arm か節の後ろの trivia</param>
    /// <returns>内側が改行を含むなら内側か他の外側と残りの捨てる方</returns>
    private static (SyntaxTriviaList Kept, SyntaxTriviaList Dropped) Ending(
        SyntaxTriviaList inner,
        SyntaxTriviaList outer
    ) => inner.Any(SyntaxKind.EndOfLineTrivia) ? (inner, outer) : (outer, inner);
}
