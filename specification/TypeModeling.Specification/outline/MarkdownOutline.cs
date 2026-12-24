using System.Globalization;
using System.Text.RegularExpressions;

namespace TypeModeling.Specification;

/// <summary>Markdown の見出しの節としての取り出し</summary>
/// <remarks>
/// ATX の見出し(# から ######)の読み取り
/// code の fence(``` と ~~~)の中の読み飛ばし
/// 全ての段の見出しの節
/// 見出しの節の範囲: 次の見出しまでの本文(1 段目の見出しの節では文書の導入も含む範囲)
/// anchor: GitHub と mdBook が見出しから作る id と同じ
/// id の作り方: 表題を小文字にし文字・数字・_・- 以外を消して空白を - にした形
/// 同じ id の 2 回目以降への -1 か -2 などの付加
/// 末尾の {#id} で id を指定した見出しでのその id の使用
/// 参照の link([文][label] と [label])の扱い: 文書が label を定義したときだけの link
/// </remarks>
public static partial class MarkdownOutline
{
    /// <summary>文書の節の取り出し</summary>
    /// <param name="text">Markdown の本文</param>
    /// <returns>節
    /// 文書の中の順</returns>
    public static IReadOnlyList<OutlineSection> Read(string text)
    {
        var labels = Prose(text)
            .Select(line => Definition().Match(line))
            .Where(definition => definition.Success)
            .Select(definition => Label(definition.Groups["label"].Value))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        return
        [
            .. Prose(text)
                .Select(line => AtxHeading().Match(line))
                .Where(heading => heading.Success)
                .Select(heading =>
                {
                    var id = ExplicitId().Match(heading.Groups["title"].Value);
                    var title = Plain(
                        id.Success ? id.Groups["title"].Value : heading.Groups["title"].Value,
                        label => labels.Contains(Label(label))
                    );
                    return new OutlineSection(
                        Unique(id.Success ? id.Groups["id"].Value : Slug(title), seen),
                        title
                    );
                }),
        ];
    }

    /// <summary>Markdown の一行から書式を外した本文の作成</summary>
    /// <param name="markdown">Markdown の一行</param>
    /// <param name="defined">参照の link の label を文書が定義しているか</param>
    /// <returns>code span の中身・link の文・escape した文字を残し強調の記号と HTML の tag を消した本文
    /// 定義の無い label の参照は書いたままの形</returns>
    public static string Plain(string markdown, Func<string, bool> defined) =>
        Inline()
            .Replace(markdown, match =>
                match.Groups switch
                {
                    var groups when groups["code"].Success => groups["content"].Value,
                    var groups when groups["url"].Success => Plain(groups["text"].Value, defined),
                    var groups
                        when groups["text"].Success
                            && defined(
                                groups["ref"].Length > 0
                                    ? groups["ref"].Value
                                    : groups["text"].Value
                            ) => Plain(groups["text"].Value, defined),
                    var groups when groups["text"].Success =>
                        $"[{Plain(groups["text"].Value, defined)}]{(groups["ref"].Success ? $"[{groups["ref"].Value}]" : "")}",
                    var groups when groups["escaped"].Success => groups["escaped"].Value,
                    _ => "",
                }
            )
            .Trim();

    /// <summary>表題からの GitHub と mdBook の id の作成</summary>
    /// <param name="title">書式を外した表題</param>
    /// <returns>id</returns>
    public static string Slug(string title) =>
        string.Concat(
            title
                .ToLowerInvariant()
                .Select(character =>
                    character switch
                    {
                        _ when IsKept(character) => character.ToString(),
                        _ when char.IsWhiteSpace(character) => "-",
                        _ => "",
                    }
                )
        );

    private static bool IsKept(char character) =>
        char.IsLetterOrDigit(character)
        || character is '_' or '-'
        || CharUnicodeInfo.GetUnicodeCategory(character)
            is UnicodeCategory.NonSpacingMark
                or UnicodeCategory.SpacingCombiningMark;

    private static string Unique(string slug, Dictionary<string, int> seen)
    {
        var result = slug;
        while (seen.ContainsKey(result))
        {
            seen[slug] += 1;
            result = $"{slug}-{seen[slug]}";
        }

        seen[result] = 0;
        return result;
    }

    /// <summary>label の比較の形
    /// 大文字と小文字の Ordinal の無視での比較と続く空白の一つへの縮約</summary>
    private static string Label(string label) => Whitespace().Replace(label.Trim(), " ");

    /// <summary>code の fence の外で字下げの code でない行
    /// 行頭の字下げを外した形</summary>
    private static IEnumerable<string> Prose(string text)
    {
        string? fence = null;
        foreach (var line in text.Split('\n').Select(line => line.TrimEnd('\r')))
        {
            var body = line.TrimStart(' ');
            var indented = line.Length - body.Length > 3;
            var marker = FenceMarker().Match(body);
            if (!indented && marker.Success)
            {
                fence = Fence(fence, marker);
            }
            else if (fence is null && !indented)
            {
                yield return body;
            }
        }
    }

    /// <summary>fence の行を読んだ後の fence
    /// 開いていないときの開始
    /// 同じ記号で同じ長さ以上の情報の無い行での終了</summary>
    private static string? Fence(string? open, Match marker) =>
        open switch
        {
            null => marker.Groups["run"].Value,
            _ when marker.Groups["run"].Value[0] == open[0]
                    && marker.Groups["run"].Length >= open.Length
                    && string.IsNullOrWhiteSpace(marker.Groups["info"].Value) => null,
            _ => open,
        };

    [GeneratedRegex(@"^(?<run>`{3,}|~{3,})(?<info>.*)$")]
    private static partial Regex FenceMarker();

    [GeneratedRegex(@"^#{1,6}(?:[ \t]+(?<title>.*?))?(?:[ \t]+#+)?[ \t]*$")]
    private static partial Regex AtxHeading();

    [GeneratedRegex(@"^(?<title>.*?)\s*\{#(?<id>[\w-]+)\}$")]
    private static partial Regex ExplicitId();

    [GeneratedRegex(@"^\[(?<label>[^\]]+)\]:")]
    private static partial Regex Definition();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(
        @"(?<code>`+)(?<content>.+?)\k<code>|!?\[(?<text>[^\]]*)\](?:\((?<url>[^)]*)\)|\[(?<ref>[^\]]*)\])?|<[^>]+>|\\(?<escaped>[^\w\s])|\*+|(?<!\w)_+(?=\w)|(?<=\w)_+(?!\w)"
    )]
    private static partial Regex Inline();
}
