using System.Text.RegularExpressions;

namespace TypeModeling.Specification;

/// <summary>Rust reference の Markdown からの rule の識別子の節としての取り出し</summary>
/// <remarks>
/// Rust reference の規範の一つ一つに置く「r[識別子]」の行と描いた page での id="r-識別子" の anchor
/// 見出しより細かく見出しの rule も含む rule の全体による文書の全ての規範の網羅
/// 表題: rule の直後の見出しの文か直後の段落の最初の文
/// 文で始まらない rule(文法の block など)の表題: 識別子
/// Rust reference の描画が定義の無い [名前] も rule と標準の library への link にするための全ての角括弧の link の文としての読み取り
/// </remarks>
public static partial class RustReferenceOutline
{
    /// <summary>文書の節の取り出し</summary>
    /// <param name="text">Rust reference の Markdown の本文</param>
    /// <returns>節
    /// 文書の中の順</returns>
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
                    return new OutlineSection(
                        $"r-{id}",
                        Title(Paragraph(lines, rule.Index + 1)) ?? id
                    );
                }),
        ];
    }

    /// <summary>rule の後の最初の段落
    /// 引用の記号と注意書きの種類の行を外した形</summary>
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
            [var first, ..] when Heading().Match(first) is { Success: true } heading =>
                MarkdownOutline.Plain(heading.Groups["title"].Value, Linked),
            _ => MarkdownOutline.Plain(
                FirstSentence(
                    ListMarker()
                        .Replace(string.Join(" ", paragraph.Select(line => line.Trim())), "")
                ),
                Linked
            ),
        };

    /// <summary>最初の文
    /// code span の中の記号と略語(e.g.・i.e.・etc.・vs.)の点では切らない区切り</summary>
    private static string FirstSentence(string markdown) =>
        Sentence().Match(markdown) is { Success: true } sentence ? sentence.Value : markdown;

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

    [GeneratedRegex(
        @"^(?:(?<code>`+).+?\k<code>|[^`])+?[.!?](?<!\b(?:e\.g|i\.e|etc|vs)\.)(?=\s|$)"
    )]
    private static partial Regex Sentence();
}
