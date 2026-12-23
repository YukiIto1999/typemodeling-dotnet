using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.ResultUsage;

namespace TypeModeling.Analyzers.Tests;

/// <summary>Result と Option でない union の Value の case 型への cast の検出</summary>
public sealed class UnionValueCastTests
{
    private const string Cases = """
        using System.Runtime.CompilerServices;

        namespace Probe;

        public interface IAnimal;
        public class Cat : IAnimal;
        public sealed class Kitten : Cat;
        public sealed class Dog : IAnimal;

        """;

    private const string Use = """

        internal static class Use
        {
            internal static Cat Case(Pet pet) => (Cat)pet.Value!;
            internal static Kitten Narrower(Pet pet) => (Kitten)pet.Value!;
            internal static IAnimal Base(Pet pet) => (IAnimal)pet.Value!;
            internal static object Boxed(Pet pet) => (object)pet.Value!;
            internal static Cat? As(Pet pet) => pet.Value as Cat;
            internal static bool Pattern(Pet pet) => pet.Value is Cat;
        }
        """;

    /// <summary>[Union] と Case で宣言した class と struct の union での TYPMOD016</summary>
    /// <param name="kind">union の型の種類</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments("class")]
    [Arguments("struct")]
    public async Task Casting_the_value_of_a_declared_union_is_rejected(string kind)
    {
        var messages = await Messages(
            Cases
                + $$"""
                [Union]
                public partial {{kind}} Pet
                {
                    partial void Case(Cat value);
                    partial void Case(Dog value);
                }
                """
                + Use,
            LanguageVersion.CSharp14
        );

        await Assert
            .That(messages)
            .IsEquivalentTo([
                "Pet の Value を case 型へ cast すると、他の case で例外になる。網羅した switch 式、型の照合で取り出す。",
                "Pet の Value を case 型へ cast すると、他の case で例外になる。網羅した switch 式、型の照合で取り出す。",
            ]);
    }

    /// <summary>C# 15 の union 宣言での TYPMOD016</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Casting_the_value_of_a_language_union_is_rejected()
    {
        var messages = await Messages(
            Cases + "public union Pet(Cat, Dog);\n" + Use,
            LanguageVersion.Preview
        );

        await Assert.That(messages.Count).IsEqualTo(2);
    }

    /// <summary>自前の構築子を持つ custom union での TryGetValue を示す TYPMOD016</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Casting_the_value_of_a_custom_union_points_to_its_TryGetValue()
    {
        var messages = await Messages(
            Cases
                + """
                [Union]
                public readonly struct Pet : IUnion
                {
                    public Pet(Cat value) => Value = value;
                    public Pet(Dog value) => Value = value;
                    public object? Value { get; }
                    public bool TryGetValue(out Cat? value) { value = Value as Cat; return value is not null; }
                }
                """
                + Use,
            LanguageVersion.CSharp14
        );

        await Assert
            .That(messages)
            .IsEquivalentTo([
                "Pet の Value を case 型へ cast すると、他の case で例外になる。網羅した switch 式、型の照合、TryGetValue で取り出す。",
                "Pet の Value を case 型へ cast すると、他の case で例外になる。網羅した switch 式、型の照合、TryGetValue で取り出す。",
            ]);
    }

    /// <summary>union の generator を通した compilation に TYPMOD016 の analyzer を当てた診断の文</summary>
    /// <param name="source">検査対象の C# source</param>
    /// <param name="version">言語の版</param>
    /// <returns>診断の文</returns>
    private static async Task<ImmutableArray<string>> Messages(
        string source,
        LanguageVersion version
    )
    {
        var diagnostics = await UnionFixture
            .Generate(source, version)
            .WithAnalyzers([new ResultUsageAnalyzer()])
            .GetAnalyzerDiagnosticsAsync()
            .WithoutAnalyzerFailures();
        return
        [
            .. diagnostics.Select(diagnostic =>
                diagnostic.GetMessage(CultureInfo.InvariantCulture)
            ),
        ];
    }
}
