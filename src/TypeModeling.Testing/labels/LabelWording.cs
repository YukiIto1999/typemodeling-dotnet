using System.Text.RegularExpressions;

namespace TypeModeling.Testing.Labels;

/// <summary>日本語のラベルの一行の文末と句読点の判定</summary>
/// <remarks>
/// 規約のうち文字で決まるもの
/// 末尾の仮名の形による用言の終わりの近似
/// </remarks>
internal static partial class LabelWording
{
    /// <summary>引用とコードと URL の代わりに置く一語</summary>
    internal const string Placeholder = "X";

    /// <summary>平仮名と片仮名と漢字と長音と踊り字の正規表現</summary>
    private const string Letter =
        @"[\u3041-\u309F\u30A1-\u30FA\u30FC-\u30FF\u3005\u3400-\u4DBF\u4E00-\u9FFF\uFF66-\uFF9F]";

    /// <summary>文末の後に続いてよい記号</summary>
    private static readonly char[] Trailers =
    [
        '。',
        '、',
        '.',
        ',',
        ' ',
        '\u3000',
        '」',
        '』',
        ':',
        '：',
        '・',
        '*',
    ];

    /// <summary>一行のラベルの違反の種類</summary>
    /// <param name="line">コメントの記号を外した一行</param>
    /// <returns>違反の種類の英語の名前か日本語の無い行と見出しと表の行での空</returns>
    internal static IEnumerable<string> IssuesOf(string line)
    {
        var label = Quotation().Replace(ItemHead().Replace(line.Trim(), ""), Placeholder);
        if (!JapaneseLetter().IsMatch(label) || Structure().IsMatch(label))
            yield break;

        if (Punctuation().IsMatch(label))
            yield return "punctuation";
        if (SpaceBetweenWords().IsMatch(label))
            yield return "space for punctuation";
        if (Bundler().IsMatch(label))
            yield return "bundling";

        var ending = EndingOf(label);
        if (PoliteEnding().IsMatch(ending))
            yield return "polite ending";
        else if (PredicateEnding().IsMatch(ending) && !NounEnding().IsMatch(ending))
            yield return "predicate ending";
    }

    /// <summary>行末の記号と括弧書きを外した文末</summary>
    /// <param name="label">引用を一語に替えたラベル</param>
    /// <returns>括弧の外の文末か全体が括弧書きの行での括弧の中の文末</returns>
    private static string EndingOf(string label)
    {
        var ending = label.TrimEnd(Trailers);
        while (ending.EndsWith(')') || ending.EndsWith('）'))
        {
            var opening = OpeningOf(ending);
            ending = (opening > 0 ? ending[..opening] : ending[(opening + 1)..^1]).TrimEnd(
                Trailers
            );
        }

        return ending;
    }

    /// <summary>末尾の閉じ括弧と対になる開き括弧の位置</summary>
    /// <param name="text">閉じ括弧で終わる文字列</param>
    /// <returns>開き括弧の位置か前の行で開いた括弧での -1</returns>
    private static int OpeningOf(string text)
    {
        var depth = 0;
        for (var index = text.Length - 1; index >= 0; index--)
        {
            depth += text[index] switch
            {
                ')' or '）' => 1,
                '(' or '（' => -1,
                _ => 0,
            };
            if (depth == 0)
                return index;
        }

        return -1;
    }

    /// <summary>日本語の文字</summary>
    [GeneratedRegex(Letter)]
    private static partial Regex JapaneseLetter();

    /// <summary>箇条の項目の先頭の記号と番号</summary>
    [GeneratedRegex(@"^(?:[-*]\s+|・\s*|[0-9]+[.)]\s+)")]
    private static partial Regex ItemHead();

    /// <summary>URL とコードの引用と引用符か鉤括弧の引用</summary>
    [GeneratedRegex("""https?://\S+|`[^`]*`|"[^"]*"|“[^”]*”|「[^」]*」|『[^』]*』""")]
    private static partial Regex Quotation();

    /// <summary>見出しと表と罫線の行の先頭</summary>
    [GeneratedRegex(@"^(?:[#|]|──|---|===)")]
    private static partial Regex Structure();

    /// <summary>全角と半角の句読点と日本語の直後の , と .</summary>
    [GeneratedRegex("[。、｡､，．]|(?<=" + Letter + ")[,.]")]
    private static partial Regex Punctuation();

    /// <summary>読点の代わりに日本語の語の間に置いた空白</summary>
    [GeneratedRegex(Letter + @"[ \t\u3000]+" + Letter)]
    private static partial Regex SpaceBetweenWords();

    /// <summary>二つの関心を束ねる接続詞</summary>
    /// <remarks>動詞の「及ぶ」と補助動詞の「得る」が続く「及び得る」の除外</remarks>
    [GeneratedRegex("(?:および|及び)(?!得|うる)|または|又は")]
    private static partial Regex Bundler();

    /// <summary>「です」「ます」の類の文末</summary>
    [GeneratedRegex("(?:です|ます|でした|ました|ません|ましょう|ください)$")]
    private static partial Regex PoliteEnding();

    /// <summary>動詞か形容詞か助動詞の終止形の文末</summary>
    /// <remarks>「違い」「扱い」のような動詞の名詞形と分けるための一字の漢字の形容詞の語幹の列挙</remarks>
    [GeneratedRegex(
        "(?:[うくぐすつぬぶむるただず]|ない|無い|しい|たい|やすい|にくい|づらい|がたい|っぽい|よい|いい|かい|さい|きい|べき"
            + "|[高低長短早速遅古若多強弱広狭重軽近遠良善悪安深浅薄濃太細固硬堅緩鋭鈍痛熱暑寒丸青赤白黒甘辛荒粗偉温]い)$"
    )]
    private static partial Regex PredicateEnding();

    /// <summary>用言の終わりと同じ仮名で終わる名詞と副詞と助詞</summary>
    [GeneratedRegex(
        "(?:ずつ|よう|ほう|向こう|また|まだ|あいだ|多く|近く|遠く|いつ|いくつ|ひとつ|ふたつ|[一二三四五六七八九十幾0-9 ]つ|はず|まず|必ず|同じく|かつ|つつ)$"
    )]
    private static partial Regex NounEnding();
}
