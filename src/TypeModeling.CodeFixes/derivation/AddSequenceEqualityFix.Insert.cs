using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Simplification;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace TypeModeling.CodeFixes.Derivation;

/// <summary>型の宣言の最後への Equals と GetHashCode の追加</summary>
public sealed partial class AddSequenceEqualityFix
{
    /// <summary>宣言の最後に Equals と GetHashCode を足した宣言</summary>
    /// <param name="declaration">書く型の宣言</param>
    /// <param name="equality">書く等価</param>
    /// <returns>既存の member と空行で分けて足した宣言
    /// 本体の無い宣言への本体の付与</returns>
    internal static TypeDeclarationSyntax Insert(
        TypeDeclarationSyntax declaration,
        SequenceEquality equality
    )
    {
        var endOfLine = declaration
            .DescendantTrivia()
            .FirstOrDefault(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia));
        var newLine = endOfLine.IsKind(SyntaxKind.EndOfLineTrivia)
            ? endOfLine.ToFullString()
            : CarriageReturnLineFeed.ToFullString();
        var typeIndent = Indentation(declaration.GetLeadingTrivia());
        var memberIndent = declaration
            .Members.Select(member => Indentation(member.GetLeadingTrivia()))
            .FirstOrDefault(found =>
                found.Length > typeIndent.Length
                && found.StartsWith(typeIndent, System.StringComparison.Ordinal)
            )
            ?? typeIndent + DefaultIndentUnit;
        var unit = memberIndent.Substring(typeIndent.Length);
        var first = Separator(declaration.Members, newLine);
        var added = new[] { equality.EqualsMethod(), equality.HashCodeMethod() }.Select(
            (lines, index) =>
                Member(lines, index == 0 ? first : newLine, newLine, memberIndent, unit)
        );
        if (!declaration.OpenBraceToken.IsKind(SyntaxKind.OpenBraceToken))
        {
            var semicolon = declaration.SemicolonToken;
            return declaration
                .WithSemicolonToken(default)
                .WithOpenBraceToken(
                    Token(
                        Indent(typeIndent).Insert(0, EndOfLine(newLine)),
                        SyntaxKind.OpenBraceToken,
                        TriviaList(EndOfLine(newLine))
                    )
                )
                .WithCloseBraceToken(
                    Token(Indent(typeIndent), SyntaxKind.CloseBraceToken, semicolon.TrailingTrivia)
                )
                .WithMembers(List(added));
        }

        if (
            declaration.Members.Count == 0
            && !declaration.OpenBraceToken.TrailingTrivia.Any(trivia =>
                trivia.IsKind(SyntaxKind.EndOfLineTrivia)
            )
        )
            declaration = WithOpenBraceLine(declaration, typeIndent, newLine);

        var open = declaration.OpenBraceToken;
        var close = declaration.CloseBraceToken;
        if (close.LeadingTrivia.All(trivia => trivia.IsKind(SyntaxKind.WhitespaceTrivia)))
            close = close.WithLeadingTrivia(Indent(typeIndent));

        return declaration
            .WithOpenBraceToken(open)
            .WithMembers(declaration.Members.AddRange(added))
            .WithCloseBraceToken(close);
    }

    /// <summary>member の無い一行の本体の開き括弧を宣言の字下げの行に置いた宣言</summary>
    /// <param name="declaration">本体が「{ }」の宣言</param>
    /// <param name="typeIndent">宣言の字下げ</param>
    /// <param name="newLine">改行</param>
    /// <returns>見出しの行に続く開き括弧を次の行へ移して開き括弧の後で改行する宣言</returns>
    private static TypeDeclarationSyntax WithOpenBraceLine(
        TypeDeclarationSyntax declaration,
        string typeIndent,
        string newLine
    )
    {
        var previous = declaration.OpenBraceToken.GetPreviousToken();
        if (!previous.TrailingTrivia.Any(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia)))
        {
            declaration = declaration.ReplaceToken(
                previous,
                previous.WithTrailingTrivia(
                    previous.TrailingTrivia.Where(trivia =>
                        !trivia.IsKind(SyntaxKind.WhitespaceTrivia)
                    )
                )
            );
            declaration = declaration.WithOpenBraceToken(
                declaration.OpenBraceToken.WithLeadingTrivia(
                    Indent(typeIndent).Insert(0, EndOfLine(newLine))
                )
            );
        }

        return declaration.WithOpenBraceToken(
            declaration.OpenBraceToken.WithTrailingTrivia(EndOfLine(newLine))
        );
    }

    /// <summary>既存の member と足す member の間の改行</summary>
    /// <param name="members">既存の member</param>
    /// <param name="newLine">改行</param>
    /// <returns>member が無いときの空か最後の member の行を閉じて一行空ける改行</returns>
    private static string Separator(SyntaxList<MemberDeclarationSyntax> members, string newLine)
    {
        if (members.Count == 0)
            return "";

        return members[members.Count - 1]
            .GetTrailingTrivia()
            .Any(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            ? newLine
            : newLine + newLine;
    }

    /// <summary>行から作る member の宣言</summary>
    private static MemberDeclarationSyntax Member(
        IReadOnlyList<SequenceEqualityLine> lines,
        string prefix,
        string newLine,
        string memberIndent,
        string unit
    )
    {
        var text =
            prefix
            + string.Concat(
                lines.Select(line =>
                    memberIndent
                    + string.Concat(Enumerable.Repeat(unit, line.Depth))
                    + line.Text
                    + newLine
                )
            );
        return ParseMemberDeclaration(text)!.WithAdditionalAnnotations(Simplifier.Annotation);
    }

    /// <summary>最初の token の前の字下げ</summary>
    private static string Indentation(SyntaxTriviaList leading) =>
        leading.Count > 0 && leading[leading.Count - 1].IsKind(SyntaxKind.WhitespaceTrivia)
            ? leading[leading.Count - 1].ToFullString()
            : "";

    /// <summary>字下げの trivia</summary>
    /// <param name="indentation">字下げの文字列</param>
    /// <returns>空の字下げでの空の並びか空白の trivia 一つの並び</returns>
    private static SyntaxTriviaList Indent(string indentation) =>
        indentation.Length == 0 ? TriviaList() : TriviaList(Whitespace(indentation));
}
