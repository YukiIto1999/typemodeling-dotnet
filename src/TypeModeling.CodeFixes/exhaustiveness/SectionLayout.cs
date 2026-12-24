using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TypeModeling.CodeFixes.Exhaustiveness;

/// <summary>足す switch の節の trivia</summary>
/// <param name="LabelLeading">ラベルの前の字下げ</param>
/// <param name="ColonTrailing">ラベルの colon の後</param>
/// <param name="StatementLeading">文の前の字下げ</param>
/// <param name="StatementTrailing">文の後</param>
internal sealed record SectionLayout(
    SyntaxTriviaList LabelLeading,
    SyntaxTriviaList ColonTrailing,
    SyntaxTriviaList StatementLeading,
    SyntaxTriviaList StatementTrailing
)
{
    /// <summary>default 節と同じ字下げと改行の位置の trivia</summary>
    /// <param name="statement">節を足す switch 文</param>
    /// <param name="fallback">default 節</param>
    /// <returns>default 節がラベルの次の行に文を置くときは次の行に・同じ行に置くときは同じ行に文を置く trivia
    /// comment の写しの省略</returns>
    internal static SectionLayout Of(SwitchStatementSyntax statement, SwitchSectionSyntax fallback)
    {
        var space = SyntaxFactory.TriviaList(SyntaxFactory.Space);
        var newLine = statement
            .DescendantTrivia()
            .FirstOrDefault(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia));
        var lineEnd = newLine.IsKind(SyntaxKind.EndOfLineTrivia)
            ? SyntaxFactory.TriviaList(newLine)
            : space;
        var labelLeading = Indentation(fallback.GetLeadingTrivia());
        if (
            fallback
                .Labels.Last()
                .ColonToken.TrailingTrivia.Any(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia))
        )
            return new(
                labelLeading,
                lineEnd,
                Indentation(fallback.Statements[0].GetLeadingTrivia()),
                lineEnd
            );

        var endsLine = fallback
            .Statements.Last()
            .GetTrailingTrivia()
            .Any(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia));
        return new(labelLeading, space, default, endsLine ? lineEnd : space);
    }

    /// <summary>最後の改行の後の空白</summary>
    /// <param name="trivia">token の前の trivia</param>
    /// <returns>行の先頭からの字下げ</returns>
    private static SyntaxTriviaList Indentation(SyntaxTriviaList trivia)
    {
        var start = trivia.Count;
        while (start > 0 && trivia[start - 1].IsKind(SyntaxKind.WhitespaceTrivia))
            start--;

        return SyntaxFactory.TriviaList(trivia.Skip(start));
    }
}
