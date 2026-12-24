using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Analyzers.Tests;

/// <summary>record と record struct に書く等価</summary>
public sealed partial class AddSequenceEqualityFixTests
{
    /// <summary>派生の sealed record の基底の等価と列の要素と他の member の比較
    /// 基底の hash への畳み込み</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Derived_record_compares_sequence_by_elements()
    {
        const string declarations = """
            using TypeModeling.Domain;

            [Closed]
            public abstract record Shape;

            public sealed record Polygon(int[] Points, string? Name) : Shape;

            """;
        const string cases = """
            public static class Cases
            {
                public static (string, bool, bool)[] All()
                {
                    var a = new Polygon(new[] { 1, 2 }, "p");
                    var b = new Polygon(new[] { 1, 2 }, "p");
                    var empty = new Polygon(null!, null);
                    return
                    [
                        ("same elements", a == b, true),
                        ("same hash", a.GetHashCode() == b.GetHashCode(), true),
                        ("other elements", a == new Polygon(new[] { 1, 3 }, "p"), false),
                        ("other name", a == new Polygon(new[] { 1, 2 }, "q"), false),
                        ("both null", empty == new Polygon(null!, null), true),
                        ("one null", a == empty, false),
                        ("null hash", empty.GetHashCode() == new Polygon(null!, null).GetHashCode(), true),
                    ];
                }
            }
            """;

        var fixedSource = await Fix(
            declarations + cases + Check,
            Environment(LanguageVersion.CSharp14)
        );

        await Assert
            .That(fixedSource)
            .Contains("public sealed record Polygon(int[] Points, string? Name) : Shape\n{");
        await Assert.That(fixedSource).Contains("public bool Equals(Polygon? other) =>");
        await Assert.That(fixedSource).Contains("public override int GetHashCode()");
        await Assert.That(fixedSource).EndsWith(cases + Check);
        await Assert.That(Failures(fixedSource, Environment(LanguageVersion.CSharp14))).IsEmpty();
    }

    /// <summary>sealed でない根の record の virtual の Equals での型の比較
    /// 派生の record での根の等価の使用</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Root_record_compares_equality_contract()
    {
        const string source =
            """
                using System.Collections.Generic;
                using TypeModeling.Domain;

                [Closed]
                public abstract record Shape(List<string?> Tags)
                {
                    public int Version { get; init; }
                }

                public sealed record Circle(List<string?> Tags, double Radius) : Shape(Tags);

                public sealed record Square(List<string?> Tags, double Radius) : Shape(Tags);

                public static class Cases
                {
                    public static (string, bool, bool)[] All()
                    {
                        var circle = new Circle(new List<string?> { "a", null }, 1);
                        return
                        [
                            ("same elements", circle == new Circle(new List<string?> { "a", null }, 1), true),
                            ("same hash", circle.GetHashCode() == new Circle(new List<string?> { "a", null }, 1).GetHashCode(), true),
                            ("other case", (Shape)circle == new Square(new List<string?> { "a", null }, 1), false),
                            ("other root member", circle == (circle with { Version = 2 }), false),
                            ("other elements", circle == new Circle(new List<string?> { "a" }, 1), false),
                        ];
                    }
                }
                """ + Check;

        var environment = Environment(LanguageVersion.CSharp14);
        var fixedSource = await Fix(source, environment);

        await Assert.That(fixedSource).Contains("public virtual bool Equals(Shape? other) =>");
        await Assert.That(fixedSource).Contains("&& EqualityContract == other.EqualityContract");
        await Assert.That(fixedSource).Contains("var hash = EqualityContract.GetHashCode();");
        await Assert.That(Failures(fixedSource, environment)).IsEmpty();
    }

    /// <summary>union の case の record struct の null の検査と型の比較の不在
    /// 既定の値の null の列の等しさ</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Record_struct_case_compares_default_values()
    {
        const string source =
            """
                using System.Collections.Generic;
                using System.Runtime.CompilerServices;

                public readonly record struct Bag(List<int> Items) { }

                [Union]
                public partial struct Holder
                {
                    partial void Case(Bag value);
                    partial void Case(int value);
                }

                public static class Cases
                {
                    public static (string, bool, bool)[] All() =>
                    [
                        ("same elements", new Bag(new List<int> { 1 }) == new Bag(new List<int> { 1 }), true),
                        ("same hash", new Bag(new List<int> { 1 }).GetHashCode() == new Bag(new List<int> { 1 }).GetHashCode(), true),
                        ("default", default(Bag) == default(Bag), true),
                        ("default and empty", default(Bag) == new Bag(new List<int>()), false),
                    ];
                }
                """ + Check;

        var environment = Environment(LanguageVersion.CSharp14);
        var fixedSource = await Fix(source, environment);

        await Assert
            .That(fixedSource)
            .Contains(
                """
                public readonly record struct Bag(List<int> Items)
                {
                    public bool Equals(Bag other) =>
                        ReferenceEquals(Items, other.Items) || Items is not null && other.Items is not null && System.Linq.Enumerable.SequenceEqual(Items, other.Items);
                """
            );
        await Assert.That(fixedSource).Contains("var hash = 17;");
        await Assert.That(Failures(fixedSource, environment)).IsEmpty();
    }
}
