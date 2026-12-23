namespace TypeModeling.Analyzers.Tests;

/// <summary>AnalyzerReleases の表の一行
/// Changed の行の新しい分類と重大度</summary>
/// <param name="Id">診断の ID</param>
/// <param name="Category">分類</param>
/// <param name="Severity">重大度
/// 既定で無効な診断での Disabled</param>
internal sealed record ReleaseRule(string Id, string Category, string Severity);

/// <summary>AnalyzerReleases の一つの節</summary>
/// <param name="Version">版
/// Unshipped.md の節での <see cref="ReleaseFiles.Unshipped"/> の名前</param>
/// <param name="Tables">表(New・Removed・Changed)ごとの行</param>
internal sealed record ReleaseSection(
    string Version,
    IReadOnlyDictionary<string, List<ReleaseRule>> Tables
)
{
    /// <summary>表の行
    /// 表が無いときの空</summary>
    /// <param name="table">表の名前(New・Removed・Changed)</param>
    /// <returns>表の行</returns>
    public IReadOnlyList<ReleaseRule> Rules(string table) => Tables.GetValueOrDefault(table) ?? [];
}

/// <summary>AnalyzerReleases の診断ごとの履歴</summary>
/// <param name="Added">New の行を置いた節の版</param>
/// <param name="Removed">Removed の行を置いた節の版
/// 無いときの null</param>
/// <param name="Current">最後の New か Changed の行</param>
internal sealed record RuleHistory(string Added, string? Removed, ReleaseRule Current);

/// <summary>analyzer の project の AnalyzerReleases.Shipped.md と AnalyzerReleases.Unshipped.md</summary>
/// <remarks>
/// 診断の記述と release の表の一致(RS2000 から RS2008)の検査は analyzer の project の build
/// ここでの役割は仕様の catalog と照らすための版の節ごとの表の読み取り
/// </remarks>
internal static class ReleaseFiles
{
    /// <summary>Unshipped.md の節の版の名前</summary>
    public const string Unshipped = "Unshipped";

    private const string ReleaseHeading = "## Release ";

    /// <summary>Shipped.md の版の節
    /// ファイルの順
    /// 先頭の版の無い部分は版を空の文字列にした節</summary>
    public static IReadOnlyList<ReleaseSection> ShippedSections { get; } =
        Parse(Load("AnalyzerReleases.Shipped.md"), "");

    /// <summary>Unshipped.md の節
    /// 版の見出しがあるときの二つ目以降の節</summary>
    public static IReadOnlyList<ReleaseSection> UnshippedSections { get; } =
        Parse(Load("AnalyzerReleases.Unshipped.md"), Unshipped);

    /// <summary>Shipped.md の節を順に当てて最後に Unshipped.md の節を当てた診断ごとの履歴</summary>
    public static IReadOnlyDictionary<string, RuleHistory> Histories { get; } =
        Fold([.. ShippedSections, .. UnshippedSections]);

    /// <summary>表の節への分割</summary>
    /// <param name="text">ファイルの内容</param>
    /// <param name="leading">最初の版の見出しより前の部分の版の名前</param>
    /// <returns>節
    /// 先頭は最初の見出しより前の部分</returns>
    public static IReadOnlyList<ReleaseSection> Parse(string text, string leading)
    {
        var current = new Dictionary<string, List<ReleaseRule>>(StringComparer.Ordinal);
        var sections = new List<ReleaseSection> { new(leading, current) };
        var table = "";
        foreach (var line in text.Split('\n').Select(line => line.TrimEnd('\r')))
        {
            if (line.StartsWith(ReleaseHeading, StringComparison.Ordinal))
            {
                current = new Dictionary<string, List<ReleaseRule>>(StringComparer.Ordinal);
                sections.Add(new(line[ReleaseHeading.Length..].Trim(), current));
            }
            else if (line.StartsWith("### ", StringComparison.Ordinal))
            {
                table = line[4..].Replace("Rules", "", StringComparison.Ordinal).Trim();
            }
            else if (IsRow(line))
            {
                var cells = line.Split('|').Select(cell => cell.Trim()).ToArray();
                current.TryAdd(table, []);
                current[table].Add(new(cells[0], cells[1], cells[2]));
            }
        }

        return sections;
    }

    /// <summary>節を順に当てた診断ごとの履歴</summary>
    /// <param name="sections">古い順の節</param>
    /// <returns>New の行を一度でも置いた診断の履歴</returns>
    public static IReadOnlyDictionary<string, RuleHistory> Fold(
        IEnumerable<ReleaseSection> sections
    )
    {
        var histories = new Dictionary<string, RuleHistory>(StringComparer.Ordinal);
        foreach (var section in sections)
        {
            foreach (var rule in section.Rules("New"))
            {
                histories[rule.Id] = new(section.Version, null, rule);
            }

            foreach (
                var rule in section.Rules("Changed").Where(rule => histories.ContainsKey(rule.Id))
            )
            {
                histories[rule.Id] = histories[rule.Id] with { Current = rule };
            }

            foreach (
                var id in section
                    .Rules("Removed")
                    .Select(rule => rule.Id)
                    .Where(histories.ContainsKey)
            )
            {
                histories[id] = histories[id] with { Removed = section.Version };
            }
        }

        return histories;
    }

    private static bool IsRow(string line) =>
        line.Contains('|', StringComparison.Ordinal)
        && !line.StartsWith("Rule ID", StringComparison.Ordinal)
        && !line.StartsWith('-');

    private static string Load(string name)
    {
        using var stream =
            typeof(ReleaseFiles).Assembly.GetManifestResourceStream($"releases/{name}")
            ?? throw new InvalidOperationException($"releases/{name} が埋め込まれていない");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
