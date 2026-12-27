using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Corpus.Tests;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>TYPMOD302 が報告する Value への照合と報告しない照合の境界</summary>
public sealed partial class UnionMatchingMigrationFixTests
{
    /// <summary>union への照合にしても全ての arm に当たる値の残る照合の書き換えと compile</summary>
    /// <param name="before">移行前の member</param>
    /// <param name="after">移行後の member</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments(
        "static int F(Pet p) => p.Value switch { Cat c => 1, Dog d => 2, _ => 4 };",
        "static int F(Pet p) => p switch { Cat c => 1, Dog d => 2, _ => 4 };"
    )]
    [Arguments(
        "static int F(Pet p) => p.Value switch { Cat c => 1, not Cat => 3 };",
        "static int F(Pet p) => p switch { Cat c => 1, not Cat => 3 };"
    )]
    [Arguments(
        "static int F(Pet p) => p.Value switch { Cat c => 1, object o => 3, null => 4 };",
        "static int F(Pet p) => p switch { Cat c => 1, object o => 3, { Value: null } => 4 };"
    )]
    [Arguments(
        "static int F(Pet p) => p.Value switch { Cat { Age: 1 } => 1, Dog d => 2, null => 3, _ => 4 };",
        "static int F(Pet p) => p switch { Cat { Age: 1 } => 1, Dog d => 2, { Value: null } => 3, _ => 4 };"
    )]
    [Arguments(
        "static int F(Pet p) => p.Value switch { Cat c => 1, Dog d when d.GetHashCode() > 1 => 2, null => 3, _ => 4 };",
        "static int F(Pet p) => p switch { Cat c => 1, Dog d when d.GetHashCode() > 1 => 2, { Value: null } => 3, _ => 4 };"
    )]
    [Arguments(
        "static int F(Number n) => n.Value switch { 0 => 1, 1 => 2, string => 4, null => 5, _ => 6 };",
        "static int F(Number n) => n switch { 0 => 1, 1 => 2, string => 4, { Value: null } => 5, _ => 6 };"
    )]
    [Arguments(
        "static int F(Flag f) => f.Value switch { true => 1, string => 4, null => 5, _ => 6 };",
        "static int F(Flag f) => f switch { true => 1, string => 4, { Value: null } => 5, _ => 6 };"
    )]
    [Arguments(
        "static int F(Box b) => b.Value switch { Size { Name: \"a\" } => 1, Size { Name: \"b\" } => 2, string => 4, null => 5, _ => 6 };",
        "static int F(Box b) => b switch { Size { Name: \"a\" } => 1, Size { Name: \"b\" } => 2, string => 4, { Value: null } => 5, _ => 6 };"
    )]
    [Arguments(
        "static int F(Zoo z) => z.Value switch { Cat => 1, IAnimal => 5, _ => 6 };",
        "static int F(Zoo z) => z switch { Cat => 1, IAnimal => 5, _ => 6 };"
    )]
    [Arguments(
        "static int F(Pet p) { switch (p.Value) { case Cat c: return 1; case Dog d: return 2; case null: return 3; default: return 4; } }",
        "static int F(Pet p) { switch (p) { case Cat c: return 1; case Dog d: return 2; case { Value: null }: return 3; default: return 4; } }"
    )]
    [Arguments(
        "static int F(Pet p) { switch (p.Value) { case Cat c: return 1; case Dog d: goto default; default: return 2; } }",
        "static int F(Pet p) { switch (p) { case Cat c: return 1; case Dog d: goto default; default: return 2; } }"
    )]
    [Arguments(
        "static int F(Pet p, int q) => (p.Value, q) switch { (Cat, 1) => 1, (Cat, 2) => 2, (Dog, _) => 2, (null, _) => 3, _ => 4 };",
        "static int F(Pet p, int q) => (p, q) switch { (Cat, 1) => 1, (Cat, 2) => 2, (Dog, _) => 2, ({ Value: null }, _) => 3, _ => 4 };"
    )]
    [Arguments(
        "static int F(Pet p, int q) => (q, p.Value) switch { (1, Cat) => 1, (_, Dog) => 2, _ => 3 };",
        "static int F(Pet p, int q) => (q, p) switch { (1, Cat) => 1, (_, Dog) => 2, _ => 3 };"
    )]
    [Arguments(
        "static int F(Number n) => n.Value switch { < 0 => 1, > 0 => 2, string => 3, null => 4, _ => 5 };",
        "static int F(Number n) => n switch { < 0 => 1, > 0 => 2, string => 3, { Value: null } => 4, _ => 5 };"
    )]
    [Arguments(
        "static int F(Pet p, int q) => (p.Value, q) switch { (_, 0) => 1, (_, 1) => 2, _ => 3 };",
        "static int F(Pet p, int q) => (p, q) switch { (_, 0) => 1, (_, 1) => 2, _ => 3 };"
    )]
    [Arguments(
        "static int F(Pet p, int q) { switch ((p.Value, q)) { case (Cat, 1): return 1; case (Dog, _): return 2; default: return 3; } }",
        "static int F(Pet p, int q) { switch ((p, q)) { case (Cat, 1): return 1; case (Dog, _): return 2; default: return 3; } }"
    )]
    [Arguments(
        "static bool F(Pet p) => p.Value is not null;",
        "static bool F(Pet p) => p is { Value: not null };"
    )]
    [Arguments("static bool F(Pet p) => p.Value is Cat;", "static bool F(Pet p) => p is Cat;")]
    [Arguments(
        "static Func<Pet, bool> F() => p => p.Value is Cat;",
        "static Func<Pet, bool> F() => p => p is Cat;"
    )]
    [Arguments(
        "static async Task<bool> F(Task<Pet> p) => (await p).Value is Cat;",
        "static async Task<bool> F(Task<Pet> p) => (await p) is Cat;"
    )]
    public async Task Matching_with_a_value_left_for_every_arm_migrates(string before, string after)
    {
        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(UnionMatchingSource.Use(before), null),
            SpecifiedFixes.MigrateUnionMatching,
            UnionMatchingSource.Preview
        );

        await Assert.That(failure).IsNull();
        await Assert.That(migrated!.Source).IsEqualTo(UnionMatchingSource.Use(after));
        await Assert.That(FixCompilation.Errors(UnionMatchingSource.Preview, migrated)).IsEmpty();
    }
}
