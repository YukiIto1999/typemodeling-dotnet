using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Corpus.Tests;
using static TypeModeling.Analyzers.Tests.AddMissingCasesFixTests;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>switch 文の位置から名指せない派生を持つ閉じた class の値の switch 文の網羅の判定</summary>
/// <remarks>名指せない派生の扱わない case としての数え
/// 理由: 外側からは書けない節でも値として届く派生</remarks>
public sealed class UnnamableSubtypeStatementTests
{
    /// <summary>[Closed] の属性で閉じた class と private の派生の宣言</summary>
    private const string AttributeShape = """
        namespace Probe;

        [TypeModeling.Domain.Closed]
        public abstract class Shape
        {
            private sealed class Hidden : Shape { }
        }

        public sealed class Circle : Shape { }


        """;

    /// <summary>C# 15 の closed で閉じた class と private の派生の宣言</summary>
    private const string ModifierShape = """
        namespace Probe;

        public closed class Shape
        {
            private sealed class Hidden : Shape { }
        }

        public sealed class Circle : Shape { }


        """;

    /// <summary>default 節の無い文の名指せない派生の TYPMOD033 での報告</summary>
    /// <param name="declaration">閉じた class の宣言</param>
    /// <param name="version">宣言を書ける言語の版</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments(AttributeShape, LanguageVersion.CSharp14)]
    [Arguments(ModifierShape, LanguageVersion.Preview)]
    public async Task Reports_a_statement_without_default_that_cannot_name_a_subtype(
        string declaration,
        LanguageVersion version
    )
    {
        var reported = await Reported(declaration + Describer(""), version);

        await Assert.That(Ids(reported)).IsEquivalentTo(["TYPMOD033"]);
    }

    /// <summary>default 節が throw だけの文の名指せない派生の TYPMOD025 での報告</summary>
    /// <param name="declaration">閉じた class の宣言</param>
    /// <param name="version">宣言を書ける言語の版</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments(AttributeShape, LanguageVersion.CSharp14)]
    [Arguments(ModifierShape, LanguageVersion.Preview)]
    public async Task Reports_a_throwing_default_statement_that_cannot_name_a_subtype(
        string declaration,
        LanguageVersion version
    )
    {
        var reported = await Reported(
            declaration + Describer("default: throw new System.InvalidOperationException();"),
            version
        );

        await Assert.That(Ids(reported)).IsEquivalentTo(["TYPMOD025"]);
    }

    /// <summary>一部の case だけを扱う意図の throw でない default 節の文の報告の対象外</summary>
    /// <param name="declaration">閉じた class の宣言</param>
    /// <param name="version">宣言を書ける言語の版</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments(AttributeShape, LanguageVersion.CSharp14)]
    [Arguments(ModifierShape, LanguageVersion.Preview)]
    public async Task Reports_nothing_for_a_default_section_that_does_not_throw(
        string declaration,
        LanguageVersion version
    )
    {
        var reported = await Reported(declaration + Describer("default: break;"), version);

        await Assert.That(reported).IsEmpty();
    }

    /// <summary>可視の派生だけを扱う switch 文を持つ class</summary>
    /// <param name="fallback">最後に置く default 節</param>
    /// <returns>閉じた class の外側の switch 文の source</returns>
    private static string Describer(string fallback) => $$"""
        public static class Describer
        {
            public static void Describe(Shape shape)
            {
                switch (shape)
                {
                    case Circle _:
                        break;
                    {{fallback}}
                }
            }
        }
        """;

    /// <summary>扱わない case の診断</summary>
    /// <param name="source">検査する source</param>
    /// <param name="version">言語の版</param>
    /// <returns>TYPMOD025 と TYPMOD033 の診断の本文</returns>
    private static Task<IReadOnlyList<string>> Reported(string source, LanguageVersion version) =>
        CodeFixApplication.Reported(
            new FixSources(source, null),
            SpecifiedFixes.AddMissingCases,
            Probe with
            {
                ParseOptions = new CSharpParseOptions(version),
            }
        );

    /// <summary>診断の本文の ID</summary>
    /// <param name="reported">診断の本文</param>
    /// <returns>本文の先頭の ID</returns>
    private static IEnumerable<string> Ids(IReadOnlyList<string> reported) =>
        reported.Select(text => text[..text.IndexOf(':', StringComparison.Ordinal)]);
}
