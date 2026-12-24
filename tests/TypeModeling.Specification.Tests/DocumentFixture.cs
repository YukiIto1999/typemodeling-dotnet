using System.Globalization;
using System.Text.RegularExpressions;
using TypeModeling.Specification;

namespace TypeModeling.Specification.Tests;

/// <summary>test の assembly に埋め込んだ利用者向けの文書を読み節と表と診断の ID を取り出す道具</summary>
internal static partial class DocumentFixture
{
    /// <summary>埋め込んだ文書の本文</summary>
    /// <param name="resource">文書の file 名</param>
    /// <returns>改行を LF に揃えた本文</returns>
    internal static string Document(string resource)
    {
        using var stream = typeof(DocumentFixture).Assembly.GetManifestResourceStream(
            $"docs/{resource}"
        )
            ?? throw new InvalidOperationException(
                $"{resource} が test の assembly に埋め込まれていない"
            );
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }

    /// <summary>二段の見出しの節の本文</summary>
    /// <param name="document">文書の本文</param>
    /// <param name="heading">節の見出しの行</param>
    /// <returns>見出しの次の行から次の二段の見出しの前までの本文</returns>
    internal static string Section(string document, string heading)
    {
        var start = document.IndexOf($"\n{heading}\n", StringComparison.Ordinal);
        if (start < 0)
            throw new InvalidOperationException($"見出し {heading} が無い");

        start += heading.Length + 2;
        var end = document.IndexOf("\n## ", start, StringComparison.Ordinal);
        return end < 0 ? document[start..] : document[start..end];
    }

    /// <summary>変更履歴の一つの版の節の本文</summary>
    /// <param name="changelog">変更履歴の本文</param>
    /// <param name="version">版
    /// 未出荷の節の Unreleased</param>
    /// <returns>版の見出しから次の版の見出しの前までの本文
    /// 版の節が無いときの null</returns>
    internal static string? Release(string changelog, string version)
    {
        var start = changelog.IndexOf($"\n## [{version}]", StringComparison.Ordinal);
        if (start < 0)
            return null;

        var end = changelog.IndexOf("\n## [", start + 1, StringComparison.Ordinal);
        return end < 0 ? changelog[start..] : changelog[start..end];
    }

    /// <summary>版の節の中の三段の見出しの節の本文</summary>
    /// <param name="release">版の節の本文</param>
    /// <param name="heading">節の見出しの行</param>
    /// <returns>見出しの次の行から次の三段の見出しの前までの本文
    /// 節が無いときの空</returns>
    internal static string Subsection(string release, string heading)
    {
        var start = release.IndexOf($"\n{heading}\n", StringComparison.Ordinal);
        if (start < 0)
            return "";

        start += heading.Length + 2;
        var end = release.IndexOf("\n### ", start, StringComparison.Ordinal);
        return end < 0 ? release[start..] : release[start..end];
    }

    /// <summary>節の最初の表の行</summary>
    /// <param name="resource">文書の file 名</param>
    /// <param name="section">節の本文</param>
    /// <param name="columns">表の列の数</param>
    /// <param name="breaches">列の数が違う行を足す食い違い</param>
    /// <returns>見出しの行と区切りの行を除き列の数が合う行の前後の空白を除いた欄</returns>
    internal static List<string[]> Rows(
        string resource,
        string section,
        int columns,
        List<string> breaches
    )
    {
        var rows = new List<string[]>();
        foreach (
            var line in section
                .Split('\n')
                .SkipWhile(line => !line.StartsWith('|'))
                .TakeWhile(line => line.StartsWith('|'))
                .Skip(2)
        )
        {
            var cells = line.Trim().Trim('|').Split('|').Select(cell => cell.Trim()).ToArray();
            if (cells.Length == columns)
                rows.Add(cells);
            else
                breaches.Add(
                    $"{resource}: 表の行の列が {cells.Length} で {columns} でない: {line}"
                );
        }

        return rows;
    }

    /// <summary>表が挙げる ID と仕様が求める ID の食い違い</summary>
    /// <param name="resource">文書の file 名</param>
    /// <param name="heading">表の節の見出し</param>
    /// <param name="listed">表が挙げる ID</param>
    /// <param name="expected">仕様が求める ID</param>
    /// <returns>重複・欠落・余分の ID の食い違い</returns>
    internal static IEnumerable<string> SetBreaches(
        string resource,
        string heading,
        IEnumerable<string> listed,
        IEnumerable<string> expected
    )
    {
        var listedIds = listed.ToList();
        var expectedIds = expected.ToHashSet(StringComparer.Ordinal);
        return listedIds
            .GroupBy(id => id, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => $"{resource} {heading}: {group.Key} が重複する")
            .Concat(
                expectedIds
                    .Except(listedIds, StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal)
                    .Select(id => $"{resource} {heading}: {id} が無い")
            )
            .Concat(
                listedIds
                    .Except(expectedIds, StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal)
                    .Select(id => $"{resource} {heading}: {id} は仕様が求めない")
            );
    }

    /// <summary>本文が挙げる診断の ID
    /// 範囲の書き方(TYPMOD007 to TYPMOD011・TYPMOD101–103)の間の ID への展開</summary>
    /// <param name="text">本文</param>
    /// <returns>診断の ID</returns>
    internal static HashSet<string> MentionedIds(string text)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var groups in DiagnosticMention().Matches(text).Select(match => match.Groups))
        {
            var first = int.Parse(groups["first"].Value, CultureInfo.InvariantCulture);
            var last = groups["last"].Success
                ? int.Parse(groups["last"].Value, CultureInfo.InvariantCulture)
                : first;
            for (var number = first; number <= last; number++)
                ids.Add($"TYPMOD{number.ToString("000", CultureInfo.InvariantCulture)}");
        }

        return ids;
    }

    /// <summary>言語の版の文書での書き方</summary>
    /// <param name="version">言語の版</param>
    /// <returns>C# 7.3 か C# 9 のような書き方</returns>
    internal static string VersionText(LanguageVersion version)
    {
        var value = (int)version;
        return value % 100 == 0 ? $"C# {value / 100}" : $"C# {value / 100}.{value % 100}";
    }

    /// <summary>実行時の文書での書き方</summary>
    /// <param name="runtime">実行時</param>
    /// <returns>target framework の名前</returns>
    internal static string RuntimeText(Runtime runtime) =>
        runtime switch
        {
            Runtime.NetStandard20 => "netstandard2.0",
            Runtime.Net10 => "net10.0",
            Runtime.Net11 => "net11.0",
        };

    /// <summary>本文の code span の中身</summary>
    /// <param name="text">本文</param>
    /// <returns>backtick で囲んだ中身</returns>
    internal static IEnumerable<string> CodeSpans(string text) =>
        CodeSpan().Matches(text).Select(match => match.Groups["code"].Value);

    /// <summary>本文の文
    /// 行と句点か終止符と空白での区切り</summary>
    /// <param name="text">本文</param>
    /// <returns>空でない文</returns>
    internal static IEnumerable<string> Sentences(string text) =>
        text.Split('\n')
            .SelectMany(line => SentenceEnd().Split(line))
            .Where(sentence => sentence.Length > 0);

    /// <summary>code span</summary>
    /// <returns>backtick で囲んだ中身の正規表現</returns>
    [GeneratedRegex("`(?<code>[^`]+)`")]
    private static partial Regex CodeSpan();

    /// <summary>文の終わり</summary>
    /// <returns>句点の後か終止符の後の空白の正規表現</returns>
    [GeneratedRegex(@"(?<=。)|(?<=\.)\s+")]
    private static partial Regex SentenceEnd();

    /// <summary>言語の診断の ID</summary>
    /// <returns>CS と四桁の数の正規表現</returns>
    [GeneratedRegex(@"\bCS\d{4}\b")]
    internal static partial Regex CompilerDiagnostic();

    /// <summary>診断の ID とその範囲の書き方</summary>
    /// <returns>TYPMOD と三桁の数と続く範囲の終わりの正規表現</returns>
    [GeneratedRegex(@"TYPMOD(?<first>\d{3})(?:(?:–| to )(?:TYPMOD)?(?<last>\d{3}))?")]
    private static partial Regex DiagnosticMention();
}

/// <summary>README の表の読み方</summary>
/// <param name="Resource">文書の file 名</param>
/// <param name="DiagnosticsHeading">診断の表の節の見出しの行</param>
/// <param name="MigrationHeading">移行の表の節の見出しの行</param>
/// <param name="Level">既定の重大度の書き方</param>
/// <param name="FeaturesHeading">機能の表の節の見出しの行</param>
/// <param name="ScopeHeading">機能の節の中の範囲の表の節の見出しの行</param>
/// <param name="UsageHeading">使い方の節の見出しの行</param>
/// <param name="UnionHeading">使い方の節の中の union の節の見出しの行</param>
/// <param name="Provision">提供の仕方の書き方</param>
internal sealed record Readme(
    string Resource,
    string DiagnosticsHeading,
    string MigrationHeading,
    Func<DiagnosticLevel, string> Level,
    string FeaturesHeading,
    string ScopeHeading,
    string UsageHeading,
    string UnionHeading,
    Func<Provision, string> Provision
);
