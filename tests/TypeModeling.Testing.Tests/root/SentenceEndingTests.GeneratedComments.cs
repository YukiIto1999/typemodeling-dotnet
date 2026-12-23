using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Testing.Tests;

/// <summary>generator が出力するドキュメントコメントの文字列の文末の検査</summary>
public sealed partial class SentenceEndingTests
{
    /// <summary>generator の source を置く directory の相対 path</summary>
    private const string GenerationDirectory = "src/TypeModeling.Analyzers/generation/";

    /// <summary>
    /// generator の文字列の中の /// のドキュメントコメントへの手書きのコメントと同じ規則の適用
    /// 補間の穴の位置は要素と同じ置換の文字
    /// </summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Japanese_generated_documentation_lines_are_noun_labels_without_punctuation()
    {
        var root = RepositoryRoot();
        var breaches = new List<string>();
        foreach (
            var path in (await TrackedFiles(root)).Where(path =>
                path.StartsWith(GenerationDirectory, StringComparison.Ordinal)
                && path.EndsWith(".cs", StringComparison.Ordinal)
            )
        )
        {
            var text = await File.ReadAllTextAsync(Path.Combine(root, path));
            breaches.AddRange(
                from comment in GeneratedDocumentation(text)
                where LabelBreaches(comment.Text)
                select $"{path}:{comment.Line}: {comment.Text.Trim()}"
            );
        }

        await Assert.That(string.Join('\n', breaches)).IsEmpty();
    }

    /// <summary>C# の source の文字列の literal と補間文字列の中の /// で始まる行のドキュメントコメントの本文</summary>
    /// <param name="text">generator の C# の source</param>
    /// <returns>source の行の番号と c と code の要素を除いた本文の行</returns>
    private static IEnumerable<CommentLine> GeneratedDocumentation(string text)
    {
        var root = CSharpSyntaxTree.ParseText(text, SourceOptions).GetRoot();
        return from node in root.DescendantNodes()
            let lines = node switch
            {
                LiteralExpressionSyntax literal
                    when literal.IsKind(SyntaxKind.StringLiteralExpression) => StringLines([
                    literal.Token,
                ]),
                InterpolatedStringExpressionSyntax interpolated => StringLines(
                    interpolated.Contents.Select(content =>
                        content is InterpolatedStringTextSyntax textPart
                            ? (SyntaxNodeOrToken)textPart.TextToken
                            : content
                    )
                ),
                _ => [],
            }
            from line in lines
            let match = GeneratedDocumentationLine().Match(line.Text)
            where match.Success
            from comment in DocumentationLine(match.Value)
            select comment with
            {
                Line = line.Line,
            };
    }

    /// <summary>文字列の部品の source の行ごとの値</summary>
    /// <param name="parts">literal の token か補間文字列の文字の token と穴</param>
    /// <returns>
    /// source の行の番号と文字列の値の行
    /// 一行の token の escape を解いた値
    /// 複数行の token の source のままの文字
    /// 補間の穴の位置の置換の文字
    /// </returns>
    private static List<CommentLine> StringLines(IEnumerable<SyntaxNodeOrToken> parts)
    {
        var lines = new List<(int Line, StringBuilder Text)>();
        foreach (var part in parts)
        {
            var span = part.GetLocation()!.GetLineSpan();
            var start = span.StartLinePosition.Line + 1;
            if (lines.Count == 0)
                lines.Add((start, new StringBuilder()));
            if (part.IsNode)
            {
                lines[^1].Text.Append(ElementPlaceholder);
                continue;
            }

            var token = part.AsToken();
            var multiLine = span.EndLinePosition.Line > span.StartLinePosition.Line;
            var pieces = (multiLine ? token.Text : token.ValueText)
                .ReplaceLineEndings("\n")
                .Split('\n');
            lines[^1].Text.Append(pieces[0]);
            for (var index = 1; index < pieces.Length; index++)
                lines.Add((multiLine ? start + index : start, new StringBuilder(pieces[index])));
        }

        return [.. lines.Select(line => new CommentLine(line.Line, line.Text.ToString()))];
    }

    /// <summary>文字列の中の一行のドキュメントコメントの本文</summary>
    /// <param name="line">/// で始まる一行</param>
    /// <returns>c と code の要素を除いた本文の行</returns>
    /// <remarks>行ごとの解析で閉じない要素の残りの本文の文字の扱い</remarks>
    private static IEnumerable<CommentLine> DocumentationLine(string line)
    {
        var declaration = CSharpSyntaxTree
            .ParseText(line + "\nclass C { }", SourceOptions)
            .GetRoot()
            .DescendantNodes()
            .OfType<ClassDeclarationSyntax>()
            .Single();
        return declaration
            .GetLeadingTrivia()
            .Select(trivia => trivia.GetStructure())
            .OfType<DocumentationCommentTriviaSyntax>()
            .SelectMany(DocumentationText);
    }

    /// <summary>行頭の空白の後の /// から行末まで</summary>
    [GeneratedRegex(@"(?<=^\s*)///.*$")]
    private static partial Regex GeneratedDocumentationLine();
}
