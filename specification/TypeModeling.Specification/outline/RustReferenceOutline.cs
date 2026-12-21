using System.Text.RegularExpressions;

namespace TypeModeling.Specification;

/// <summary>Rust reference の Markdown から、rule の識別子を節として取り出す</summary>
/// <remarks>
/// Rust reference は規範の一つ一つに「r[識別子]」の行を置き、描いた page はそれを id="r-識別子" の anchor にする。
/// rule は見出しより細かく、見出しの rule も含むので、rule の全体が文書の全ての規範を覆う。
/// 表題は rule の直後の見出しの文か、直後の段落の最初の文で、文で始まらない rule(文法の block など)は識別子。
/// Rust reference の描画は定義の無い [名前] も rule と標準の library への link にするので、角括弧は全て link の文として読む
/// </remarks>
public static partial class RustReferenceOutline
{
    /// <summary>文書の節を取り出す</summary>
    /// <param name="text">Rust reference の Markdown の本文</param>
    /// <returns>節。文書の中の順</returns>
    public static IReadOnlyList<OutlineSection> Read(string text)
    {
        var lines = text.Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
        return
        [
            .. lines
                .Select((line, index) => (Rule: Rule().Match(line), Index: index))
                .Where(rule => rule.Rule.Success)
                .Select(rule =>
                {
                    var id = rule.Rule.Groups["id"].Value;
                    return new OutlineSection($"r-{id}", Title(Paragraph(lines, rule.Index + 1)) ?? id);
                }),
        ];
    }

    /// <summary>rule の後の最初の段落。引用の記号と、注意書きの種類の行は外す</summary>
    private static string[] Paragraph(string[] lines, int start) =>
    [
        .. lines
            .Skip(start)
            .SkipWhile(string.IsNullOrWhiteSpace)
            .TakeWhile(line => !string.IsNullOrWhiteSpace(line) && !Rule().IsMatch(line))
            .Select(line => Quote().Replace(line, ""))
            .Where(line => !Admonition().IsMatch(line)),
    ];

    private static string? Title(string[] paragraph) =>
        paragraph switch
        {
            [] => null,
            [var first, ..] when Fence().IsMatch(first) || first.StartsWith('<') => null,
            [var first, ..] when Heading().Match(first) is { Success: true } heading => MarkdownOutline.Plain(heading.Groups["title"].Value, Linked),
            _ => MarkdownOutline.Plain(FirstSentence(ListMarker().Replace(string.Join(" ", paragraph.Select(line => line.Trim())), "")), Linked),
        };

    /// <summary>最初の文。code span の中の記号と、略語(e.g.、i.e.、etc.、vs.)の点では文を切らない</summary>
    private static string FirstSentence(string markdown) => Sentence().Match(markdown) is { Success: true } sentence ? sentence.Value : markdown;

    private static bool Linked(string label) => true;

    [GeneratedRegex(@"^r\[(?<id>[^\]\s]+)\]$")]
    private static partial Regex Rule();

    [GeneratedRegex(@"^(?:>\s?)+")]
    private static partial Regex Quote();

    [GeneratedRegex(@"^\[![\w-]+\]$")]
    private static partial Regex Admonition();

    [GeneratedRegex(@"^\s*(?:`{3,}|~{3,})")]
    private static partial Regex Fence();

    [GeneratedRegex(@"^#{1,6}\s+(?<title>.+?)\s*#*$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^(?:[*+-]|\d+[.)])\s+")]
    private static partial Regex ListMarker();

    [GeneratedRegex(@"^(?:(?<code>`+).+?\k<code>|[^`])+?[.!?](?<!\b(?:e\.g|i\.e|etc|vs)\.)(?=\s|$)")]
    private static partial Regex Sentence();
}
