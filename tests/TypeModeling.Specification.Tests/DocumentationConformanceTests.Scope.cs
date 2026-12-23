using System.Text.RegularExpressions;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;
using static TypeModeling.Specification.Tests.DocumentFixture;

namespace TypeModeling.Specification.Tests;

/// <summary>README の機能の表と範囲の表が仕様の能力の提供と一致することの確認</summary>
public sealed partial class DocumentationConformanceTests
{
    /// <summary>
    /// README の機能の表での移行の書き換えの全ての列挙と各行の言語の形へのその書き換えの後の形が要る最も古い版の記述
    /// 書き換えの無い言語の形への仕様が予定する版だけの記述
    /// 範囲の表でのどれかの言語の版か実行時で代替か不可能になる能力のちょうど一行ずつの列挙
    /// 由来の言語と帯ごとの提供の仕方と言語の版と実行時の仕様のとおりの記述
    /// </summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task The_feature_and_scope_tables_state_the_provisions_of_the_specification()
    {
        var capabilities = Capabilities.ToDictionary(capability => capability.Id);
        var origins = Catalog.Current.Sources.ToDictionary(
            entry => entry.Value,
            entry => OriginText(entry.Holder)
        );
        var limited = capabilities
            .Values.Where(capability =>
                capability.Bands.Any(band =>
                    band.Provision is Provision.ByAlternative or Provision.Impossible
                )
            )
            .ToList();
        var breaches = new List<string>();
        foreach (var readme in Readmes)
        {
            var features = Section(Document(readme.Resource), readme.FeaturesHeading);
            breaches.AddRange(FeatureBreaches(readme, features));

            var rows = Rows(
                readme.Resource,
                Subsection(features, readme.ScopeHeading),
                3,
                breaches
            );
            breaches.AddRange(
                SetBreaches(
                    readme.Resource,
                    readme.ScopeHeading,
                    rows.Select(row => row[0].Trim('`')),
                    limited.Select(capability => capability.Id)
                )
            );
            foreach (var row in rows)
            {
                if (!capabilities.TryGetValue(row[0].Trim('`'), out var capability))
                    continue;

                var from = capability
                    .References.Select(reference => origins[reference.Source])
                    .ToHashSet(StringComparer.Ordinal);
                var written = row[1]
                    .Split(',', StringSplitOptions.TrimEntries)
                    .Where(origins.ContainsValue)
                    .ToHashSet(StringComparer.Ordinal);
                if (!written.SetEquals(from))
                    breaches.Add(
                        $"{readme.Resource} {capability.Id}: 由来が {row[1]}、仕様は {Show(from)}"
                    );

                var provided = ProvisionSegments(readme, capability);
                var stated = ProvisionMention()
                    .Matches(row[2])
                    .Select(StatedSegment)
                    .ToHashSet(StringComparer.Ordinal);
                if (!stated.SetEquals(provided))
                    breaches.Add(
                        $"{readme.Resource} {capability.Id}: 提供が {Show(stated)}、仕様は {Show(provided)}"
                    );
            }
        }

        await Assert.That(string.Join("\n", breaches)).IsEmpty();
    }

    /// <summary>能力の帯の範囲の表での比べる形</summary>
    /// <remarks>提供の仕方と実行時が同じで言語の版が続く帯の一つへのまとめ
    /// 全ての実行時に当たる帯での実行時の省略</remarks>
    /// <param name="readme">README の読み方</param>
    /// <param name="capability">能力</param>
    /// <returns>提供の仕方・言語の版の範囲・実行時の組の比べる形</returns>
    private static HashSet<string> ProvisionSegments(Readme readme, Capability capability)
    {
        var versions = SupportRange.LanguageVersions.ToList();
        var segments = new HashSet<string>(StringComparer.Ordinal);
        foreach (
            var group in capability.Bands.GroupBy(band =>
                (Kind: readme.Provision(band.Provision), Runtimes: RuntimesText(band.Runtimes))
            )
        )
        {
            var ordered = group.OrderBy(band => band.From).ToList();
            var (from, to) = (ordered[0].From, ordered[0].To);
            foreach (var band in ordered.Skip(1))
            {
                if (versions.IndexOf(band.From) != versions.IndexOf(to) + 1)
                {
                    segments.Add(
                        Segment(
                            group.Key.Kind,
                            VersionText(from),
                            VersionText(to),
                            group.Key.Runtimes
                        )
                    );
                    from = band.From;
                }

                to = band.To;
            }

            segments.Add(
                Segment(group.Key.Kind, VersionText(from), VersionText(to), group.Key.Runtimes)
            );
        }

        return segments;
    }

    /// <summary>範囲の表の提供の欄の一つの帯の比べる形</summary>
    /// <param name="match">提供の書き方の一致</param>
    /// <returns>提供の仕方・言語の版の範囲・実行時の組の比べる形</returns>
    private static string StatedSegment(Match match)
    {
        var from = match.Groups["from"].Value;
        var to = match.Groups["to"].Success ? match.Groups["to"].Value : from;
        var runtimes = RuntimeMention()
            .Matches(match.Groups["runtimes"].Value)
            .Select(runtime => runtime.Value)
            .Order(StringComparer.Ordinal);
        return Segment(match.Groups["kind"].Value.Trim(), from, to, string.Join(",", runtimes));
    }

    /// <summary>帯の比べる形</summary>
    /// <param name="kind">提供の仕方の書き方</param>
    /// <param name="from">最初の言語の版の書き方</param>
    /// <param name="to">最後の言語の版の書き方</param>
    /// <param name="runtimes">実行時の書き方の組
    /// 全ての実行時のときの空</param>
    /// <returns>比べる形</returns>
    private static string Segment(string kind, string from, string to, string runtimes) =>
        $"{kind} {from}–{to} {runtimes}".TrimEnd();

    /// <summary>帯の実行時の比べる形</summary>
    /// <param name="runtimes">帯が当たる実行時</param>
    /// <returns>全ての実行時のときの空かそれ以外の名前の昇順の組</returns>
    private static string RuntimesText(IReadOnlyList<Runtime> runtimes) =>
        SupportRange.Runtimes.All(runtimes.Contains)
            ? ""
            : string.Join(",", runtimes.Select(RuntimeText).Order(StringComparer.Ordinal));

    /// <summary>参照の文書の置き場の範囲の表での由来の言語の書き方</summary>
    /// <param name="holder">文書の field を宣言する static class の名前</param>
    /// <returns>言語の名前</returns>
    private static string OriginText(string holder) =>
        holder switch
        {
            nameof(CSharpSources) => "C#",
            nameof(FSharpSources) => "F#",
            nameof(RustSources) => "Rust",
            _ => throw new InvalidOperationException($"参照の文書の置き場 {holder} の言語が無い"),
        };

    /// <summary>範囲の表の提供の欄の一つの帯</summary>
    /// <returns>提供の仕方と括弧の中の言語の版の範囲と実行時の正規表現</returns>
    [GeneratedRegex(
        @"(?<kind>[^;、()]+?)\s*\((?<from>C# \d+(?:\.\d+)?)(?:–(?<to>C# \d+(?:\.\d+)?))?(?<runtimes>[^)]*)\)"
    )]
    private static partial Regex ProvisionMention();

    /// <summary>実行時の target framework の名前</summary>
    /// <returns>正規表現</returns>
    [GeneratedRegex(@"net\w*?\d+\.\d+")]
    private static partial Regex RuntimeMention();
}
