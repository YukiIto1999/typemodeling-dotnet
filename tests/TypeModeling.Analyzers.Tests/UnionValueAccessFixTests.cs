using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.UnionPattern;
using TypeModeling.Analyzers.Generation.Union;
using TypeModeling.CodeFixes.Union;
using TypeModeling.Corpus.Tests;
using static TypeModeling.Analyzers.Tests.UnionFixture;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>TYPMOD026 と TYPMOD027 の code fix による C# 15 より前の版の union への照合の Value への照合への書き換え</summary>
public sealed partial class UnionValueAccessFixTests
{
    private const string Declarations = """
        using System.Runtime.CompilerServices;

        public sealed class Cat
        {
            public Cat(string name) { Name = name; }

            public string Name { get; }
        }

        public sealed class Dog { }

        [Union]
        public partial struct Pet
        {
            partial void Case(Cat value);
            partial void Case(Dog value);
        }

        """;

    private static readonly FixEnvironment Probe = new(
        new CSharpParseOptions(LanguageVersion.CSharp14),
        new CSharpCompilationOptions(
            OutputKind.DynamicallyLinkedLibrary,
            nullableContextOptions: NullableContextOptions.Enable
        ),
        CompilationReferences.Platform,
        [new UnionGenerator().AsSourceGenerator()],
        [new UnionPatternAnalyzer()],
        [new AddUnionValueAccessFix(), new UseUnionValueExpressionFix()]
    );

    /// <summary>switch 式の対象への .Value の追加
    /// when・or・not の中の { Value: p } の戻し
    /// 二項の p の not の下での括弧の包み</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Switch_expression_reads_value_and_unwraps_value_patterns_under_combinators()
    {
        const string source =
            Declarations
            + """
                public static class Use
                {
                    public static string Describe(Pet pet) =>
                        pet switch
                        {
                            Cat c when c.Name == "Tama" => "tama",
                            Cat or Dog => "pet",
                            not { Value: Cat or Dog } => "other",
                        };
                }
                """;
        const string expected =
            Declarations
            + """
                public static class Use
                {
                    public static string Describe(Pet pet) =>
                        pet.Value switch
                        {
                            Cat c when c.Name == "Tama" => "tama",
                            Cat or Dog => "pet",
                            not (Cat or Dog) => "other",
                        };
                }
                """;

        await AssertFixed(source, expected, SpecifiedFixes.AddUnionValueAccess);
    }

    /// <summary>switch 文の型のラベル・when・default と is の型の演算子でのラベルを変えない対象への .Value の追加</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Switch_statement_labels_and_is_type_keep_their_types_against_value()
    {
        const string source =
            Declarations
            + """
                public static class Use
                {
                    public static string Describe(Pet pet, bool loud)
                    {
                        if (pet is Dog)
                            return "dog";
                        switch (pet)
                        {
                            case Cat c when loud:
                                return c.Name.ToUpperInvariant();
                            case Cat:
                                return "cat";
                            default:
                                return "none";
                        }
                    }
                }
                """;
        const string expected =
            Declarations
            + """
                public static class Use
                {
                    public static string Describe(Pet pet, bool loud)
                    {
                        if (pet.Value is Dog)
                            return "dog";
                        switch (pet.Value)
                        {
                            case Cat c when loud:
                                return c.Name.ToUpperInvariant();
                            case Cat:
                                return "cat";
                            default:
                                return "none";
                        }
                    }
                }
                """;

        await AssertFixed(source, expected, SpecifiedFixes.AddUnionValueAccess);
    }

    /// <summary>union の nullable への { Value: p } の ?.Value への p の照合への書き換え</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Value_property_pattern_on_nullable_union_reads_value_conditionally()
    {
        const string source =
            Declarations
            + """
                public static class Use
                {
                    public static string Describe(Pet? pet) => pet is { Value: Cat c } ? c.Name : "";
                }
                """;
        const string expected =
            Declarations
            + """
                public static class Use
                {
                    public static string Describe(Pet? pet) => pet?.Value is Cat c ? c.Name : "";
                }
                """;

        await AssertFixed(source, expected, SpecifiedFixes.UseUnionValueExpression);
    }

    /// <summary>union の値そのものに当たる pattern を持つ照合と入れ子の位置の pattern への code fix の不提示</summary>
    /// <param name="match">照合の式</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments("pet switch { Cat => 1, var other => 2 }")]
    [Arguments("(pet, 1) is (Cat, 1) ? 1 : 2")]
    [Arguments("(pet, 1) is ({ Value: Cat }, 1) ? 1 : 2")]
    public async Task Matching_with_union_level_or_nested_patterns_is_not_fixed(string match)
    {
        var source =
            Declarations
            + $$"""
                public static class Use
                {
                    public static int Describe(Pet pet) => {{match}};
                }
                """;
        var fix = match.Contains("Value", StringComparison.Ordinal)
            ? SpecifiedFixes.UseUnionValueExpression
            : SpecifiedFixes.AddUnionValueAccess;

        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(source, null),
            fix,
            Probe
        );

        await Assert.That(migrated).IsNull();
        await Assert.That(failure).Contains("を提示しない");
    }

    private static async Task AssertFixed(
        string source,
        string expected,
        Specification.CodeFixSpec fix
    )
    {
        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(source, null),
            fix,
            Probe
        );

        await Assert.That(failure).IsNull();
        await Assert.That(migrated!.Source).IsEqualTo(expected);
        await Assert.That(Errors(await Run(migrated.Source))).IsEmpty();
    }
}
