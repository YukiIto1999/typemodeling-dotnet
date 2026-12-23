using System.Text.RegularExpressions;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;
using static TypeModeling.Specification.Tests.DocumentFixture;

namespace TypeModeling.Specification.Tests;

/// <summary>README の union の使い方が仕様の union の Value と null の意味と一致することの確認</summary>
public sealed partial class DocumentationConformanceTests
{
    /// <summary>
    /// README の union の使い方での仕様が union の型に認める Value の型の全ての Value とともの記述
    /// C# 15 の union の null の意味の節を参照する能力の診断のそれぞれの null とともの説明
    /// </summary>
    /// <remarks>
    /// 旧い README の誤り: 生成する Value を lowering と同じとした記述
    /// 旧い README の欠落: null を取りうる case 型の網羅の警告(TYPMOD028)と全ての case の後の null の arm への TYPMOD006 の報告の無さの記述
    /// </remarks>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task The_union_usage_states_the_value_types_and_the_null_handling_of_the_specification()
    {
        var valueTypes = Capabilities
            .Where(capability => capability.Group is Group.Union)
            .SelectMany(capability => ValueTypeMention().Matches(capability.Semantics))
            .SelectMany(match => match.Groups["type"].Captures.Select(capture => capture.Value))
            .Order(StringComparer.Ordinal)
            .Distinct()
            .ToList();
        var nullability = new SectionRef(CSharpSources.Unions, "nullability");
        var nullDiagnostics = Capabilities
            .Where(capability => capability.References.Contains(nullability))
            .SelectMany(capability => capability.Bands.SelectMany(band => EnforcedBy(band.Provision)))
            .Select(diagnostic => diagnostic.Id)
            .Order(StringComparer.Ordinal)
            .Distinct()
            .ToList();
        var breaches = new List<string>();
        foreach (var readme in Readmes)
        {
            var sentences = Sentences(Subsection(Section(Document(readme.Resource), readme.UsageHeading), readme.UnionHeading))
                .Select(sentence => (Ids: MentionedIds(sentence), Code: CodeSpans(sentence).ToHashSet(StringComparer.Ordinal)))
                .ToList();
            breaches.AddRange(
                valueTypes
                    .Where(type => !sentences.Exists(sentence => sentence.Code.Contains("Value") && sentence.Code.Contains(type)))
                    .Select(type => $"{readme.Resource} {readme.UnionHeading}: Value の型 {type} を書かない"));
            breaches.AddRange(
                nullDiagnostics
                    .Where(id => !sentences.Exists(sentence => sentence.Ids.Contains(id) && sentence.Code.Contains("null")))
                    .Select(id => $"{readme.Resource} {readme.UnionHeading}: {id} の null の扱いを書かない"));
        }

        await Assert.That(valueTypes).IsNotEmpty();
        await Assert.That(nullDiagnostics).IsNotEmpty();
        await Assert.That(string.Join("\n", breaches)).IsEmpty();
    }

    /// <summary>帯の提供の意味を守る診断</summary>
    /// <param name="provision">提供の仕方</param>
    /// <returns>診断</returns>
    private static IEnumerable<DiagnosticSpec> EnforcedBy(Provision provision) =>
        provision switch
        {
            Provision.ByLibrary library => library.EnforcedBy,
            Provision.ByAlternative alternative => alternative.EnforcedBy,
            Provision.ByLanguage or Provision.Impossible => [],
        };

    /// <summary>仕様の能力の意味が書く Value の型</summary>
    /// <returns>「object? か object の Value」の型の正規表現</returns>
    [GeneratedRegex(@"(?<type>object\??)(?: か (?<type>object\??))* の Value")]
    private static partial Regex ValueTypeMention();
}
