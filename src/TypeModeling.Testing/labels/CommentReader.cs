using System.Text.RegularExpressions;

namespace TypeModeling.Testing.Labels;

/// <summary>コメントの本文の行の取り出し</summary>
internal static partial class CommentReader
{
    /// <summary>一つの行を二つのラベルに分けるドキュメントコメントの要素の位置に置く文字</summary>
    private const string ElementBreak = "\v";

    /// <summary>空行を除いた全てのコメントの行</summary>
    /// <param name="text">file の本文</param>
    /// <param name="comments">file の書式の引用とコメントの正規表現</param>
    /// <returns>出現の順の行</returns>
    internal static IEnumerable<CommentLine> Read(string text, Regex comments)
    {
        var line = 1;
        var counted = 0;
        foreach (Match match in comments.Matches(text))
        {
            if (Body(match) is not { } body)
                continue;

            line += text.AsSpan(counted, body.Start - counted).Count('\n');
            counted = body.Start;
            foreach (var comment in Lines(body.Text, line))
                yield return comment;
        }
    }

    /// <summary>空行を除いた本文の行</summary>
    /// <param name="body">行の数を保って書式の記号を外した本文</param>
    /// <param name="first">本文の始まりの行の番号</param>
    /// <returns>出現の順の行</returns>
    private static IEnumerable<CommentLine> Lines(string body, int first) =>
        from row in body.Split('\n').Index()
        from label in row.Item.Split(ElementBreak)
        where !string.IsNullOrWhiteSpace(label)
        select new CommentLine(first + row.Index, label.Trim());

    /// <summary>照合した引用かコメントからのコメントの本文</summary>
    /// <param name="match">引用かコメントの照合</param>
    /// <returns>行の数を保って書式の記号を外した本文と始まりの位置か引用での null</returns>
    private static (int Start, string Text)? Body(Match match)
    {
        if (match.Groups["line"] is { Success: true } line)
            return (line.Index, line.Value);
        if (match.Groups["block"] is { Success: true } block)
            return (block.Index, BlockText(block.Value));
        if (match.Groups["xml"] is { Success: true } xml)
            return (xml.Captures[0].Index, XmlText(string.Join('\n', xml.Captures)));
        return null;
    }

    /// <summary>行頭の記号と JSDoc の tag とコードの例を外した本文</summary>
    /// <param name="block">開きと閉じの記号を外したコメント</param>
    /// <returns>行の数を保った本文</returns>
    private static string BlockText(string block) =>
        TagHead()
            .Replace(
                InlineTag()
                    .Replace(
                        Example().Replace(LineHead().Replace(block, ""), LineBreaks),
                        LabelWording.Placeholder
                    ),
                ""
            );

    /// <summary>C# のドキュメントコメントの要素を外した本文</summary>
    /// <param name="documentation">行頭の記号を外した連続する行</param>
    /// <returns>
    /// 行の数を保った本文
    /// 語の代わりの要素は一語
    /// 節の要素は行の区切り
    /// </returns>
    private static string XmlText(string documentation) =>
        Element()
            .Replace(documentation, element => Substitute(element.Groups) + LineBreaks(element));

    /// <summary>ドキュメントコメントの要素の代わりに置く文字列</summary>
    /// <param name="element">要素の種類を分ける group</param>
    /// <returns>語の代わりの要素での一語か節の要素での区切りかほかの要素での空</returns>
    private static string Substitute(GroupCollection element) =>
        (element["word"].Success, element["break"].Success) switch
        {
            (true, _) => LabelWording.Placeholder,
            (_, true) => ElementBreak,
            _ => "",
        };

    /// <summary>取り除く文字列の中の改行</summary>
    /// <param name="removed">取り除く文字列</param>
    /// <returns>後の行の番号を保つための同じ数の改行</returns>
    private static string LineBreaks(Match removed) => new('\n', removed.ValueSpan.Count('\n'));

    /// <summary>行頭の空白と飾りの *</summary>
    [GeneratedRegex(@"^[ \t]*\*+", RegexOptions.Multiline)]
    private static partial Regex LineHead();

    /// <summary>``` で囲んだコードと次の tag までの @example の本文</summary>
    [GeneratedRegex(
        @"^[ \t]*```[\s\S]*?^[ \t]*```.*$|^[ \t]*@example\b[\s\S]*?(?=^[ \t]*@|\z)",
        RegexOptions.Multiline
    )]
    private static partial Regex Example();

    /// <summary>{@link} の類の行の中の tag</summary>
    [GeneratedRegex(@"\{@[^}]*\}")]
    private static partial Regex InlineTag();

    /// <summary>説明の前の tag の名と型と引数の名</summary>
    [GeneratedRegex(
        @"^[ \t]*@(?:(?:param|typeParam|template|prop|property)\s+(?:\{[^}]*\}\s*)?\[?[\w.$]+\]?\s*(?:-\s*)?|\w+\s*(?:\{[^}]*\}\s*)?)",
        RegexOptions.Multiline
    )]
    private static partial Regex TagHead();

    /// <summary>C# のドキュメントコメントの要素</summary>
    [GeneratedRegex(
        """
        (?<break><code\b[^>]*>[\s\S]*?</code>)
        | (?<word><c>[\s\S]*?</c>|<!\[CDATA\[[\s\S]*?\]\]>|<[a-zA-Z][^<>]*/>)
        | (?<break></?(?:summary|remarks|param|typeparam|returns|value|exception|example|para
            |list|listheader|item|term|description|permission)\b[^<>]*>)
        | </?[a-zA-Z][^<>]*>
        """,
        RegexOptions.ExplicitCapture | RegexOptions.IgnorePatternWhitespace
    )]
    private static partial Regex Element();
}
