using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Corpus.Tests;
using static TypeModeling.Analyzers.Tests.AddMissingCasesFixTests;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>default 節の無い閉じた型の値の switch 文の TYPMOD033
/// その code fix による最後の節の後への扱わない case の節の追加</summary>
public sealed class ClosedSwitchStatementTests
{
    /// <summary>default 節の無い文の TYPMOD033 での最後の節の後への同じ字下げの扱わない派生の節の追加</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Appends_sections_after_the_last_section_of_a_statement_without_default()
    {
        const string source =
            Shapes
            + """
                public static class Describer
                {
                    public static string Describe(Shape shape)
                    {
                        var text = "";
                        switch (shape)
                        {
                            case Circle c:
                                text = "circle";
                                break;
                        }

                        return text;
                    }
                }
                """;
        const string expected =
            Shapes
            + """
                public static class Describer
                {
                    public static string Describe(Shape shape)
                    {
                        var text = "";
                        switch (shape)
                        {
                            case Circle c:
                                text = "circle";
                                break;
                            case Square _:
                                throw new global::System.NotImplementedException();
                            case Triangle _:
                                throw new global::System.NotImplementedException();
                        }

                        return text;
                    }
                }
                """;

        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(source, null),
            SpecifiedFixes.AddMissingCases,
            Probe
        );

        await Assert.That(failure).IsNull();
        await Assert.That(migrated!.Source).IsEqualTo(expected);
    }

    /// <summary>Value で初期化して書き込まないローカルの switch 文での Value の switch 文と同じ union の case の欠けの報告と節の追加</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Treats_an_unchanged_local_initialized_with_a_union_value_as_the_value()
    {
        const string source = """
            using TypeModeling.Domain;

            namespace Probe;

            public static class Describer
            {
                public static string Describe(Result<int, string> result)
                {
                    var value = result.Value;
                    var text = "";
                    switch (value)
                    {
                        case Succeeded<int> s:
                            text = "succeeded";
                            break;
                    }

                    return text;
                }
            }
            """;
        const string expected = """
            using TypeModeling.Domain;

            namespace Probe;

            public static class Describer
            {
                public static string Describe(Result<int, string> result)
                {
                    var value = result.Value;
                    var text = "";
                    switch (value)
                    {
                        case Succeeded<int> s:
                            text = "succeeded";
                            break;
                        case Failed<string> _:
                            throw new global::System.NotImplementedException();
                    }

                    return text;
                }
            }
            """;

        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(source, null),
            SpecifiedFixes.AddMissingCases,
            Probe
        );

        await Assert.That(failure).IsNull();
        await Assert.That(migrated!.Source).IsEqualTo(expected);
    }

    /// <summary>後から書き込むローカルの閉じた型の値としての網羅の不要求
    /// 理由: Value と同じ値と限らないこと</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Reports_nothing_for_a_local_written_after_its_union_value_initializer()
    {
        const string source = """
            using TypeModeling.Domain;

            namespace Probe;

            public static class Describer
            {
                public static string Describe(Result<int, string> result, object other)
                {
                    var value = result.Value;
                    value = other;
                    var text = "";
                    switch (value)
                    {
                        case Succeeded<int> s:
                            text = "succeeded";
                            break;
                    }

                    return text;
                }
            }
            """;

        var reported = await CodeFixApplication.Reported(
            new FixSources(source, null),
            SpecifiedFixes.AddMissingCases,
            Probe
        );

        await Assert.That(reported).IsEmpty();
    }

    /// <summary>一部の case だけを扱う意図の throw でない default 節の文の報告の対象外</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Reports_nothing_for_a_statement_with_a_default_section_that_does_not_throw()
    {
        const string source =
            Shapes
            + """
                public static class Describer
                {
                    public static string Describe(Shape shape)
                    {
                        switch (shape)
                        {
                            case Circle c:
                                return "circle";
                            default:
                                return "other";
                        }
                    }
                }
                """;

        var reported = await CodeFixApplication.Reported(
            new FixSources(source, null),
            SpecifiedFixes.AddMissingCases,
            Probe
        );

        await Assert.That(reported).IsEmpty();
    }
}
