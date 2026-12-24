using System.Collections.Immutable;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.UninitializedUnion;

namespace TypeModeling.Analyzers.Tests;

/// <summary>case を並べて宣言した union の struct のどの case も持たない値の構築の検出</summary>
public sealed class UninitializedUnionTests
{
    private const string Cases = """
        using System.Runtime.CompilerServices;

        namespace Probe;

        public sealed class Cat;
        public sealed class Dog;
        """;

    /// <summary>partial コンストラクタと Case の宣言の形の default と引数なしの構築の TYPMOD015</summary>
    [Test]
    public async Task Defaults_of_declared_unions_without_a_nullable_case_are_rejected()
    {
        var ids = await Ids(
            Cases
                + """
                [Union]
                public partial struct Pet
                {
                    partial void Case(Cat value);
                    partial void Case(Dog value);
                }

                [Union]
                public partial struct Toy
                {
                    partial void Case(Cat value);
                    partial void Case(Dog value);
                }

                internal static class Use
                {
                    internal static Pet Explicit() => default(Pet);
                    internal static Pet Literal() => default;
                    internal static Pet Created() => new Pet();
                    internal static Toy Case() => default(Toy);
                    internal static Toy Valid() => new Toy(new Cat());
                }
                """
        );

        await Assert.That(ids).IsEquivalentTo(["TYPMOD015", "TYPMOD015", "TYPMOD015", "TYPMOD015"]);
    }

    /// <summary>default が null の case に当たる union と利用者が default を定める custom union への不適用</summary>
    [Test]
    public async Task Defaults_that_carry_a_case_or_belong_to_a_custom_union_are_allowed()
    {
        var ids = await Ids(
            Cases
                + """
                [Union]
                public partial struct Maybe
                {
                    partial void Case(Cat value);
                    partial void Case(int? value);
                }

                [Union]
                public readonly struct Custom : IUnion
                {
                    public Custom(Cat value) => Value = value;
                    public object? Value { get; }
                }

                internal static class Use
                {
                    internal static Maybe Nullable() => default;
                    internal static Custom Handwritten() => default;
                }
                """
        );

        await Assert.That(ids).IsEmpty();
    }

    /// <summary>union の generator を通した compilation に TYPMOD015 の analyzer を当てた診断の ID</summary>
    /// <param name="source">検査対象の C# source</param>
    /// <returns>診断の ID</returns>
    private static async Task<ImmutableArray<string>> Ids(string source)
    {
        var diagnostics = await UnionFixture
            .Generate(source, LanguageVersion.CSharp14)
            .WithAnalyzers([new UninitializedUnionAnalyzer()])
            .GetAnalyzerDiagnosticsAsync()
            .WithoutAnalyzerFailures();
        return [.. diagnostics.Select(diagnostic => diagnostic.Id)];
    }
}
