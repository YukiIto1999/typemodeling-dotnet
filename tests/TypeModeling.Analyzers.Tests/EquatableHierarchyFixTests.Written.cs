using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Corpus.Tests;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>利用者の書いた基底と修飾子と comment と With を持つ case の書き換え</summary>
public sealed partial class EquatableHierarchyFixTests
{
    private static string Shape(string circle) =>
        $$"""
        using TypeModeling.Domain;

        namespace Probe;

        [Closed]
        public abstract {{(
            circle.Contains("record", StringComparison.Ordinal) ? "record" : "partial class"
        )}} Shape
        {
            {{circle}}
        }
        """;

    /// <summary>基底の並びと partial と本体の comment を保つ書き換えと compile</summary>
    /// <param name="before">書き換え前の case</param>
    /// <param name="after">書き換え後の case</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments(
        "[Equatable] public partial class Circle : System.IDisposable,System.ICloneable { public int Size { get; } public Circle(int size) => Size = size; public void Dispose() { } public object Clone() => this; }",
        null
    )]
    [Arguments(
        "[Equatable] public partial class Circle : System.IDisposable,IAnimal { public int Size { get; } public Circle(int size) => Size = size; public void Dispose() { } } public interface IAnimal;",
        "public sealed record Circle(int Size) : Shape, System.IDisposable,IAnimal { public void Dispose() { } } public interface IAnimal;"
    )]
    [Arguments(
        "[Equatable] public sealed partial class Circle : Shape, System.IDisposable { public int Size { get; } public Circle(int size) => Size = size; public void Dispose() { } }",
        "public sealed record Circle(int Size) : Shape, System.IDisposable { public void Dispose() { } }"
    )]
    [Arguments(
        "[Equatable] public partial class Circle { public int Size { get; } public Circle(int size) => Size = size; partial void Changed(); }",
        "public sealed partial record Circle(int Size) : Shape { partial void Changed(); }"
    )]
    [Arguments(
        "[Equatable] public partial class Circle\n    {\n        // empty\n    }",
        "public sealed record Circle : Shape\n    {\n        // empty\n    }"
    )]
    [Arguments(
        "[Equatable] public partial class Circle { public int Size { get; } public Circle(int size) => Size = size; public Circle WithSize(int size) => new(size + 1); public Circle Next() => WithSize(1); }",
        "public sealed record Circle(int Size) : Shape { public Circle WithSize(int size) => new(size + 1); public Circle Next() => WithSize(1); }"
    )]
    [Arguments(
        "[Equatable] public partial class Circle { public int Size { get; } public Circle(int size) => Size = size; public static bool Same(object left, object right) => left == right; }",
        "public sealed record Circle(int Size) : Shape { public static bool Same(object left, object right) => left == right; }"
    )]
    public async Task Written_parts_of_a_case_are_kept(string before, string? after)
    {
        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(Shape(before), null),
            SpecifiedFixes.MigrateEquatableClass,
            Probe
        );
        if (after is null)
        {
            await Assert.That(failure).IsNotNull();
            return;
        }

        await Assert.That(failure).IsNull();
        await Assert.That(migrated!.Source).IsEqualTo(Shape(after));
        await Assert.That(FixCompilation.Errors(Probe, migrated)).IsEmpty();
    }
}
