using System.Collections.Immutable;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.UnionPattern;

namespace TypeModeling.Analyzers.Tests;

/// <summary>C# 15 より前の版での C# 15 の union の照合と意味か可否の変わる pattern の検出</summary>
public sealed class UnionPatternTests
{
    private const string Union = """
        using System.Runtime.CompilerServices;

        namespace Probe;

        public interface IPet;
        public sealed class Cat : IPet;
        public sealed class Dog : IPet;

        [Union]
        public partial struct Pet
        {
            partial void Case(Cat value);
            partial void Case(Dog value);
        }

        public sealed class Owner
        {
            public Pet Pet { get; set; }
        }

        public struct Box
        {
            public object Value { get; set; }
        }
        """;

    private const string TypeTests =
        Union
        + """

            internal static class Use
            {
                internal static bool IsType(Pet pet) => pet is IPet;
                internal static bool Declaration(Pet pet) => pet is IPet named;
                internal static int Type(Pet pet) => pet switch { IPet => 1, _ => 0 };
                internal static bool Typed(Pet pet) => pet is IPet { };
                internal static bool Lifted(Pet? pet) => pet is IPet named;
                internal static bool Var(Pet pet) => pet is var any;
                internal static bool Itself(Pet? pet) => pet is Pet some;
                internal static bool Untyped(Pet pet) => pet is { };
                internal static bool Value(Pet pet) => pet.Value is Cat cat;
            }
            """;

    private const string ValuePatterns =
        Union
        + """

            internal static class Use
            {
                internal static bool Direct(Pet pet) => pet is { Value: Cat };
                internal static bool Extended(Owner owner) => owner is { Pet.Value: Cat };
                internal static bool Nested(Owner owner) => owner is { Pet: { Value: Dog } };
                internal static bool Nullable(Pet? pet) => pet is { HasValue: true };
                internal static bool Plain(Box box) => box is { Value: Cat };
            }
            """;

    /// <summary>型を確かめる pattern と is の型の演算子を union の値に当てたときの C# 15 より前の版での TYPMOD026</summary>
    [Test]
    public async Task Type_tests_on_union_values_before_CSharp15_are_rejected() =>
        await Assert
            .That(await Ids(TypeTests, LanguageVersion.CSharp14))
            .IsEquivalentTo(["TYPMOD026", "TYPMOD026", "TYPMOD026", "TYPMOD026", "TYPMOD026"]);

    /// <summary>拡張と入れ子の property pattern を含む union への Value の property pattern の C# 15 より前の版での TYPMOD027</summary>
    [Test]
    public async Task Value_property_patterns_on_unions_before_CSharp15_are_warned() =>
        await Assert
            .That(await Ids(ValuePatterns, LanguageVersion.CSharp9))
            .IsEquivalentTo(["TYPMOD027", "TYPMOD027", "TYPMOD027"]);

    /// <summary>C# 15 の版でのどちらの pattern の言語の union の照合としての通過</summary>
    [Test]
    public async Task Union_patterns_in_CSharp15_are_left_to_the_language()
    {
        await Assert.That(await Ids(TypeTests, LanguageVersion.Preview)).IsEmpty();
        await Assert.That(await Ids(ValuePatterns, LanguageVersion.Preview)).IsEmpty();
    }

    /// <summary>union の generator を通した compilation に TYPMOD026 と TYPMOD027 の analyzer を当てた診断の ID</summary>
    /// <param name="source">検査対象の C# source</param>
    /// <param name="version">言語の版</param>
    /// <returns>診断の ID</returns>
    private static async Task<ImmutableArray<string>> Ids(string source, LanguageVersion version)
    {
        var diagnostics = await UnionFixture
            .Generate(source, version)
            .WithAnalyzers([new UnionPatternAnalyzer()])
            .GetAnalyzerDiagnosticsAsync()
            .WithoutAnalyzerFailures();
        return [.. diagnostics.Select(diagnostic => diagnostic.Id)];
    }
}
