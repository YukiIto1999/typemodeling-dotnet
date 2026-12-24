using System.Text.RegularExpressions;
using TypeModeling.Specification;
using static TypeModeling.Specification.Tests.DocumentFixture;

namespace TypeModeling.Specification.Tests;

/// <summary>README の機能の表が仕様の移行の書き換えと予定の版と一致することの確認</summary>
public sealed partial class DocumentationConformanceTests
{
    /// <summary>機能の表の食い違い</summary>
    /// <param name="readme">README の読み方</param>
    /// <param name="features">機能の節の本文</param>
    /// <returns>書き換えの過不足と言語の形の版の食い違い</returns>
    private static List<string> FeatureBreaches(Readme readme, string features)
    {
        var breaches = new List<string>();
        var rows = Rows(readme.Resource, features, 4, breaches);
        var rewrites = Capabilities
            .SelectMany(capability => capability.Migrations)
            .SelectMany(migration =>
                migration.Fix.Fixes.Select(diagnostic => (diagnostic.Id, migration.To.Requires))
            )
            .ToLookup(pair => pair.Id, pair => pair.Requires);
        breaches.AddRange(
            SetBreaches(
                readme.Resource,
                readme.FeaturesHeading,
                rows.SelectMany(row => MentionedIds(row[3])).Distinct(),
                rewrites.Select(group => group.Key)
            )
        );
        var planned = Capabilities
            .Select(capability => capability.Planned?.Version)
            .OfType<LanguageVersion>()
            .ToHashSet();
        var versions = Enum.GetValues<LanguageVersion>().ToDictionary(VersionText);
        var written = new List<LanguageVersion>();
        foreach (var row in rows)
        {
            var known = MentionedIds(row[3]).Where(rewrites.Contains).ToList();
            var mentioned = LanguageVersionMention()
                .Matches(row[2])
                .Select(match => match.Value)
                .ToList();
            written.AddRange(mentioned.Where(versions.ContainsKey).Select(text => versions[text]));
            if (known.Count > 0)
            {
                var oldest = VersionText(known.SelectMany(id => rewrites[id]).Min());
                if (mentioned is not [var version] || version != oldest)
                    breaches.Add(
                        $"{readme.Resource} {readme.FeaturesHeading} {row[0]}: 言語の形の版が {string.Join(", ", mentioned)}、仕様は {oldest}"
                    );
            }
            else
            {
                breaches.AddRange(
                    mentioned
                        .Where(text =>
                            !versions.TryGetValue(text, out var version)
                            || !planned.Contains(version)
                        )
                        .Select(text =>
                            $"{readme.Resource} {readme.FeaturesHeading} {row[0]}: 書き換えの無い言語の形の版 {text} は仕様が予定する版でない"
                        )
                );
            }
        }

        breaches.AddRange(
            planned
                .Except(written)
                .Select(version =>
                    $"{readme.Resource} {readme.FeaturesHeading}: 仕様が予定する {VersionText(version)} の形を挙げない"
                )
        );
        return breaches;
    }

    /// <summary>文書の言語の版の書き方</summary>
    /// <returns>C# と版の数の正規表現</returns>
    [GeneratedRegex(@"C# \d+(?:\.\d+)?")]
    private static partial Regex LanguageVersionMention();
}
