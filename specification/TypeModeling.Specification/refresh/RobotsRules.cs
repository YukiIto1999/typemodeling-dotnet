namespace TypeModeling.Specification;

/// <summary>robots.txt からの一つの product token に当たる取得の規則(RFC 9309)</summary>
/// <remarks>
/// product token と大文字小文字を区別せず同じ user-agent の group の全ての合わせ
/// 無いときの * の group の合わせ
/// どれも無いときの全ての許可
/// path の従う規則: 一致する規則のうち pattern の最も長いもの
/// 同じ長さの allow と disallow での allow の優先
/// pattern の * は任意の文字の並び・末尾の $ は path の終わりの表し
/// </remarks>
public sealed class RobotsRules
{
    private static readonly string[] LineEnds = ["\r\n", "\r", "\n"];

    private readonly IReadOnlyList<(bool Allow, string Pattern)> rules;

    private RobotsRules(IReadOnlyList<(bool Allow, string Pattern)> rules) => this.rules = rules;

    /// <summary>全ての path を許す規則
    /// robots.txt が 429 の外の 4xx で取得できない相手への適用</summary>
    public static RobotsRules AllowAll { get; } = new([]);

    /// <summary>robots.txt の本文からの product token に当たる group の規則の選択</summary>
    /// <param name="text">robots.txt の本文</param>
    /// <param name="productToken">取得する側の product token</param>
    /// <returns>選んだ規則</returns>
    public static RobotsRules Parse(string text, string productToken)
    {
        var groups = Groups(text);
        var named = groups
            .Where(group => group.Agents.Contains(productToken, StringComparer.OrdinalIgnoreCase))
            .ToArray();
        var chosen =
            named.Length > 0
                ? named
                : groups
                    .Where(group => group.Agents.Contains("*", StringComparer.Ordinal))
                    .ToArray();
        return new RobotsRules(chosen.SelectMany(group => group.Rules).ToArray());
    }

    /// <summary>path の取得を許すか</summary>
    /// <param name="path">取得する URL の path と query</param>
    /// <returns>許すときの真
    /// /robots.txt の常の許可</returns>
    public bool Allows(string path) =>
        path == "/robots.txt"
        || rules
            .Where(rule => Matches(rule.Pattern, path))
            .OrderByDescending(rule => rule.Pattern.Length)
            .ThenByDescending(rule => rule.Allow)
            .Select(rule => rule.Allow)
            .DefaultIfEmpty(true)
            .First();

    /// <summary>user-agent の行の並びで始まり allow と disallow の行が続く group
    /// 空の pattern を規則にしない扱い</summary>
    private static List<(List<string> Agents, List<(bool Allow, string Pattern)> Rules)> Groups(
        string text
    )
    {
        var groups = new List<(List<string> Agents, List<(bool Allow, string Pattern)> Rules)>();
        var startsGroup = true;
        foreach (var (key, value) in Records(text))
        {
            if (key == "user-agent")
            {
                if (startsGroup)
                {
                    groups.Add(([], []));
                }

                groups[^1].Agents.Add(value);
                startsGroup = false;
            }
            else if (key is "allow" or "disallow" && groups.Count > 0)
            {
                startsGroup = true;
                if (value.Length > 0)
                {
                    groups[^1].Rules.Add((key == "allow", value));
                }
            }
        }

        return groups;
    }

    /// <summary>注釈を除いた行の小文字にした名前と値
    /// 行末は RFC 9309 §2.2 の EOL の CR と LF と CRLF の全て</summary>
    private static IEnumerable<(string Key, string Value)> Records(string text) =>
        text.Split(LineEnds, StringSplitOptions.None)
            .Select(line => line.Split('#')[0])
            .Where(line => line.Contains(':', StringComparison.Ordinal))
            .Select(line =>
                (
                    line[..line.IndexOf(':', StringComparison.Ordinal)].Trim().ToLowerInvariant(),
                    line[(line.IndexOf(':', StringComparison.Ordinal) + 1)..].Trim()
                )
            );

    /// <summary>path が pattern に一致するか
    /// * の間の部分の左から順の探索と末尾の $ があるときの最後の部分の path の終わりへの合わせ</summary>
    private static bool Matches(string pattern, string path)
    {
        var anchored = pattern.EndsWith('$');
        var parts = (anchored ? pattern[..^1] : pattern).Split('*');
        var end = path.Length;
        if (anchored)
        {
            if (parts.Length == 1)
            {
                return path == parts[0];
            }

            if (!path.EndsWith(parts[^1], StringComparison.Ordinal))
            {
                return false;
            }

            end -= parts[^1].Length;
            parts = parts[..^1];
        }

        if (parts[0].Length > end || !path.StartsWith(parts[0], StringComparison.Ordinal))
        {
            return false;
        }

        var position = parts[0].Length;
        foreach (var part in parts.Skip(1))
        {
            var found = path.IndexOf(part, position, end - position, StringComparison.Ordinal);
            if (found < 0)
            {
                return false;
            }

            position = found + part.Length;
        }

        return true;
    }
}
