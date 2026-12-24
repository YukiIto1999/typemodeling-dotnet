using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;
using static TypeModeling.Specification.Tests.DocumentFixture;

namespace TypeModeling.Specification.Tests;

/// <summary>README の union の使い方の表が仕様の union の Value の型と null の診断と一致することの確認</summary>
public sealed partial class DocumentationConformanceTests
{
    /// <summary>表の列の数
    /// case 型の null・言語版ごとの Value の型・null の arm の無い switch 式・全ての case の後の null の arm</summary>
    private static int UnionTableColumns => 1 + ValueTypeVersions.Count + 2;

    /// <summary>Value の型の決まりの言語版の昇順</summary>
    private static List<LanguageVersion> ValueTypeVersions =>
        [.. UnionCapabilities.ValueTypes.Select(rule => rule.From).Distinct().Order()];

    /// <summary>README の union の使い方の表と仕様の決まりの一致</summary>
    /// <remarks>
    /// 旧い README の誤り: 生成する Value を lowering と同じ object? とした記述
    /// 旧い README の欠落: null を取りうる case 型の網羅の警告(TYPMOD028)と全ての case の後の null の arm への TYPMOD006 の報告の無さ
    /// </remarks>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task The_union_usage_table_states_the_value_types_and_the_null_diagnostics_of_the_specification()
    {
        var breaches = Readmes
            .SelectMany(readme => UnionTableBreaches(readme, UnionSection(readme)))
            .ToList();

        await Assert.That(string.Join("\n", breaches)).IsEmpty();
    }

    /// <summary>旧い誤記と逆の主張を書いた表への食い違いの報告</summary>
    /// <param name="english">英語の README の表の行の誤記</param>
    /// <param name="japanese">日本語の README の表の行の誤記</param>
    /// <returns>確認の完了</returns>
    [Test]
    [Arguments(
        "| No | `object` | `object?` | None | None |",
        "| 取らない | `object` | `object?` | なし | なし |"
    )]
    [Arguments(
        "| Yes | `object?` | `object?` | TYPMOD028 (Warning, CS8655) | None |",
        "| 取りうる | `object?` | `object?` | TYPMOD028 (Warning, CS8655) | なし |"
    )]
    [Arguments(
        "| Yes | `object` | `object?` | None | None |",
        "| 取りうる | `object` | `object?` | なし | なし |"
    )]
    [Arguments(
        "| Yes | `object` | `object?` | TYPMOD028 (Error, CS8655) | None |",
        "| 取りうる | `object` | `object?` | TYPMOD028 (Error, CS8655) | なし |"
    )]
    [Arguments(
        "| Yes | `object` | `object?` | TYPMOD028 (Warning, CS8509) | None |",
        "| 取りうる | `object` | `object?` | TYPMOD028 (Warning, CS8509) | なし |"
    )]
    [Arguments(
        "| Yes | `object` | `object?` | TYPMOD028 (Warning, CS8655) | TYPMOD006 (Error, CS8510) |",
        "| 取りうる | `object` | `object?` | TYPMOD028 (Warning, CS8655) | TYPMOD006 (Error, CS8510) |"
    )]
    [Arguments(
        "| No | `object` | `object` | TYPMOD028 (Warning, CS8655) | None |",
        "| 取らない | `object` | `object` | TYPMOD028 (Warning, CS8655) | なし |"
    )]
    public async Task A_misstated_union_usage_table_is_reported(string english, string japanese)
    {
        foreach (var (readme, misstated) in new[] { (English, english), (Japanese, japanese) })
        {
            var section = UnionSection(readme);
            var key = misstated[..(misstated.IndexOf('|', 1) + 1)];
            var line = section
                .Split('\n')
                .Single(line => line.StartsWith(key, StringComparison.Ordinal));

            await Assert
                .That(
                    UnionTableBreaches(
                        readme,
                        section.Replace(line, misstated, StringComparison.Ordinal)
                    )
                )
                .IsNotEmpty();
        }
    }

    /// <summary>README の使い方の節の union の節</summary>
    /// <param name="readme">README の読み方</param>
    /// <returns>union の節の本文</returns>
    private static string UnionSection(Readme readme) =>
        Subsection(Section(Document(readme.Resource), readme.UsageHeading), readme.UnionHeading);

    /// <summary>union の節の表と仕様の決まりの食い違い</summary>
    /// <param name="readme">README の読み方</param>
    /// <param name="section">union の節の本文</param>
    /// <returns>見出しの言語版・欠落・余分・重複の行の食い違い</returns>
    private static List<string> UnionTableBreaches(Readme readme, string section)
    {
        var breaches = new List<string>();
        var header = section.Split('\n').FirstOrDefault(line => line.StartsWith('|'));
        if (header is null)
            return [$"{readme.Resource} {readme.UnionHeading}: Value の型と null の診断の表が無い"];

        var headings = header.Trim().Trim('|').Split('|');
        breaches.AddRange(
            ValueTypeVersions
                .Select((version, index) => (Text: VersionText(version), Column: index + 1))
                .Where(column =>
                    column.Column >= headings.Length
                    || !headings[column.Column].Contains(column.Text, StringComparison.Ordinal)
                )
                .Select(column =>
                    $"{readme.Resource} {readme.UnionHeading}: 表の {column.Column + 1} 列目の見出しが {column.Text} でない"
                )
        );
        var listed = Rows(readme.Resource, section, UnionTableColumns, breaches)
            .Select(row => string.Join(" | ", row))
            .ToList();
        var expected = UnionCapabilities.NullMatches.Select(rule =>
            string.Join(" | ", ExpectedUnionRow(readme, rule))
        );
        breaches.AddRange(SetBreaches(readme.Resource, readme.UnionHeading, listed, expected));
        return breaches;
    }

    /// <summary>仕様の決まりから組み立てた表の行</summary>
    /// <param name="readme">README の読み方</param>
    /// <param name="rule">case 型が null を取りうるかごとの null の診断の決まり</param>
    /// <returns>表の欄</returns>
    private static IEnumerable<string> ExpectedUnionRow(
        Readme readme,
        UnionCapabilities.NullMatching rule
    )
    {
        var japanese = readme == Japanese;
        yield return (rule.CaseCanBeNull, japanese) switch
        {
            (true, false) => "Yes",
            (false, false) => "No",
            (true, true) => "取りうる",
            (false, true) => "取らない",
        };
        foreach (var version in ValueTypeVersions)
            yield return $"`{UnionCapabilities.ValueTypes.Single(type => type.From == version && type.CaseCanBeNull == rule.CaseCanBeNull).Type}`";

        yield return DiagnosticCell(rule.WithoutNullArm);
        yield return DiagnosticCell(rule.NullArmAfterCases);

        string DiagnosticCell(DiagnosticSpec? diagnostic) =>
            (diagnostic, japanese) switch
            {
                ({ } spec, _) =>
                    $"{spec.Id} ({readme.Level(spec.DefaultLevel)}, {spec.LanguageCounterpart})",
                (null, true) => "なし",
                (null, false) => "None",
            };
    }
}
