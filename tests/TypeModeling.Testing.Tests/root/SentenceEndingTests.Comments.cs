using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TypeModeling.Testing.Tests;

/// <summary>file の書式ごとのコメントの本文の行の取り出し</summary>
public sealed partial class SentenceEndingTests
{
    /// <summary>ドキュメントコメントの要素と本文の外の文字の位置に置く文字</summary>
    private const char ElementPlaceholder = '\uFFFC';

    /// <summary>ドキュメントコメントを解析する C# の設定</summary>
    private static readonly CSharpParseOptions SourceOptions = new(
        Microsoft.CodeAnalysis.CSharp.LanguageVersion.Preview,
        DocumentationMode.Parse
    );

    /// <summary>一つのコメントの一行</summary>
    /// <param name="Line">1 から数えた行の番号</param>
    /// <param name="Text">コメントの記号を除いた本文</param>
    private sealed record CommentLine(int Line, string Text);

    /// <summary>file の書式のコメントの行</summary>
    /// <param name="path">リポジトリの根からの相対の path</param>
    /// <param name="text">file の本文</param>
    /// <returns>
    /// コメントの本文の行
    /// コメントを持たない書式での空
    /// </returns>
    private static IEnumerable<CommentLine> Comments(string path, string text) =>
        Path.GetExtension(path) switch
        {
            ".cs" => CSharpComments(text),
            ".csproj" or ".props" or ".targets" or ".slnx" or ".xml" => XmlComments(text),
            ".nix"
            or ".yml"
            or ".yaml"
            or ".editorconfig"
            or ".gitignore"
            or ".gitattributes"
            or ".tsv" => LineComments(text, HashComment()),
            ".txt" => LineComments(text, SlashComment()),
            _ => [],
        };

    /// <summary>C# の実装コメントとドキュメントコメントの本文の行</summary>
    /// <param name="text">C# の source</param>
    /// <returns>ドキュメントコメントは c と code の要素を除いた文字の行</returns>
    private static IEnumerable<CommentLine> CSharpComments(string text)
    {
        var tree = CSharpSyntaxTree.ParseText(text, SourceOptions);
        foreach (var trivia in tree.GetRoot().DescendantTrivia(descendIntoTrivia: false))
        {
            var start = trivia.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
            if (
                trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
                && CorpusExpectedOutput().IsMatch(trivia.ToString())
            )
                continue;
            if (
                trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
                || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)
            )
            {
                var lines = trivia.ToString().ReplaceLineEndings("\n").Split('\n');
                for (var index = 0; index < lines.Length; index++)
                    yield return new CommentLine(start + index, lines[index]);
            }
            else if (trivia.GetStructure() is DocumentationCommentTriviaSyntax documentation)
            {
                foreach (var line in DocumentationText(documentation))
                    yield return line;
            }
        }
    }

    /// <summary>ドキュメントコメントの文字を行ごとにつないだ本文</summary>
    /// <param name="documentation">ドキュメントコメント</param>
    /// <returns>
    /// 本文の文字と実体参照の行
    /// 要素の位置と c と code の要素の中の置換の文字
    /// </returns>
    private static IEnumerable<CommentLine> DocumentationText(
        DocumentationCommentTriviaSyntax documentation
    ) =>
        from token in documentation.DescendantTokens()
        where
            token.IsKind(SyntaxKind.XmlTextLiteralToken)
            || token.IsKind(SyntaxKind.XmlEntityLiteralToken)
        group token by token.GetLocation().GetLineSpan().StartLinePosition.Line + 1 into line
        select new CommentLine(line.Key, LineText(line));

    /// <summary>一行の本文の文字の token をつないだ文字列</summary>
    /// <param name="tokens">同じ行の本文の文字と実体参照の token</param>
    /// <returns>token の間の要素と本文の外の token を置換の文字に替えた本文</returns>
    private static string LineText(IEnumerable<SyntaxToken> tokens)
    {
        var text = new StringBuilder();
        int? end = null;
        foreach (var token in tokens)
        {
            var prose =
                token.Parent is not XmlTextAttributeSyntax
                && !token
                    .Parent!.AncestorsAndSelf()
                    .OfType<XmlElementSyntax>()
                    .Any(element => element.StartTag.Name.LocalName.Text is "c" or "code");
            if ((end is { } previous && previous != token.SpanStart) || !prose)
                text.Append(ElementPlaceholder);
            if (prose)
                text.Append(token.ValueText);
            end = token.Span.End;
        }

        return text.ToString();
    }

    /// <summary>XML の書式のコメントの行</summary>
    /// <param name="text">XML の本文</param>
    /// <returns>コメントの中の行</returns>
    private static IEnumerable<CommentLine> XmlComments(string text)
    {
        foreach (Match comment in XmlComment().Matches(text))
        {
            var start = text.AsSpan(0, comment.Index).Count('\n') + 1;
            var lines = comment.Groups["body"].Value.ReplaceLineEndings("\n").Split('\n');
            for (var index = 0; index < lines.Length; index++)
                yield return new CommentLine(start + index, lines[index]);
        }
    }

    /// <summary>行の途中から行末までのコメントの行</summary>
    /// <param name="text">file の本文</param>
    /// <param name="marker">コメントの本文を body の group に取る正規表現</param>
    /// <returns>コメントを持つ行のコメントの本文</returns>
    private static IEnumerable<CommentLine> LineComments(string text, Regex marker) =>
        text.ReplaceLineEndings("\n")
            .Split('\n')
            .Select((line, index) => (Match: marker.Match(line), Line: index + 1))
            .Where(line => line.Match.Success)
            .Select(line => new CommentLine(line.Line, line.Match.Groups["body"].Value));

    /// <summary>行頭か空白の後の # から行末までのコメント</summary>
    [GeneratedRegex(@"(?:^|\s)#(?<body>.*)$")]
    private static partial Regex HashComment();

    /// <summary>行頭の // のコメント</summary>
    [GeneratedRegex(@"^\s*//(?<body>.*)$")]
    private static partial Regex SlashComment();

    /// <summary>corpus の case の実行の出力の期待（文字列の literal 相当）</summary>
    [GeneratedRegex(@"^//@\s+prints\b")]
    private static partial Regex CorpusExpectedOutput();

    /// <summary>XML のコメント</summary>
    [GeneratedRegex("<!--(?<body>.*?)-->", RegexOptions.Singleline)]
    private static partial Regex XmlComment();
}
