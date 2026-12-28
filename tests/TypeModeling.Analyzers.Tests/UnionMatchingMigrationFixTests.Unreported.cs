using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Corpus.Tests;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>TYPMOD302 を報告しない照合</summary>
public sealed partial class UnionMatchingMigrationFixTests
{
    /// <summary>union への照合にすると当たる値の残らない arm かラベルを持つ照合への報告の無さ</summary>
    /// <param name="member">照合を持つ member</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments("static int F(Pet p) => p.Value switch { Cat c => 1, Dog d => 2, object o => 3 };")]
    [Arguments("static int F(Pet p) => p.Value switch { Cat c => 1, Dog d => 2, { } => 3 };")]
    [Arguments("static int F(Pet p) => p.Value switch { Cat c => 1, Dog d => 2, not null => 3 };")]
    [Arguments("static int F(Pet p) => p.Value switch { Cat => 1, Dog => 2, null => 3, _ => 4 };")]
    [Arguments(
        "static int F(Pet p) => p.Value switch { Cat => 1, Dog => 2, null => 3, var x => 4 };"
    )]
    [Arguments("static int F(Pet p) => p.Value switch { Cat or Dog or null => 1, _ => 4 };")]
    [Arguments(
        "static int F(Number n) => n.Value switch { >= 0 => 1, < 0 => 2, string => 4, null => 5, _ => 6 };"
    )]
    [Arguments(
        "static int F(Flag f) => f.Value switch { true => 1, false => 2, string => 4, null => 5, _ => 6 };"
    )]
    [Arguments(
        "static int F(Box b) => b.Value switch { Size { Big: true } => 1, Size { Big: false } => 2, string => 4, null => 5, _ => 6 };"
    )]
    [Arguments(
        "static int F(Box b) => b.Value switch { Size { Big: true or false } => 1, string => 4, null => 5, _ => 6 };"
    )]
    [Arguments(
        "static int F(Box b) => b.Value switch { Size { Big: var big } => 1, string => 4, null => 5, _ => 6 };"
    )]
    [Arguments(
        "static int F(Box b) => b.Value switch { Size(_, _) => 1, string => 4, null => 5, _ => 6 };"
    )]
    [Arguments(
        "static int F(Box b) => b.Value switch { Size { Name: not null } => 1, Size { Name: null } => 2, string => 4, null => 5, _ => 6 };"
    )]
    [Arguments(
        "static int F(Pet p) => p.Value switch { Cat => 1, Dog => 4, IAnimal => 5, _ => 6 };"
    )]
    [Arguments(
        "static int F(Pet p) { switch (p.Value) { case Cat: return 1; case Dog: return 2; case object: return 3; } return 0; }"
    )]
    [Arguments(
        "static int F(Pet p) { switch (p.Value) { case Cat: return 1; case Dog: return 2; case null: return 3; case var _: return 4; } }"
    )]
    [Arguments(
        "static int F(Pet p, int q) => (p.Value, q) switch { (Cat, _) => 1, (Dog, _) => 2, (null, _) => 3, _ => 4 };"
    )]
    [Arguments(
        "static int F(Pet p, int q) => (p.Value, q) switch { (Cat, _) => 1, (Dog, _) => 2, (object, _) => 3, _ => 4 };"
    )]
    [Arguments(
        "static int F(Pet p, bool q) => (p.Value, q) switch { (Cat, true) => 1, (Cat, false) => 2, (Dog, _) => 2, (null, _) => 3, _ => 4 };"
    )]
    [Arguments(
        "static int F(Pet p, Pet q) => (p.Value, q.Value) switch { (Cat, Cat) => 1, (Cat, Dog) => 2, (Dog, _) => 3, (Cat, not null) => 5, _ => 4 };"
    )]
    [Arguments("static bool F(Pet p) => p.Value is not (Cat or Dog or null);")]
    public async Task Matching_with_an_arm_left_without_a_value_is_not_reported(string member)
    {
        await Assert.That(await ReportedIn(UnionMatchingSource.Use(member))).IsEmpty();
    }

    /// <summary>union への照合を書けない場所か形の照合への報告の無さ</summary>
    /// <param name="member">照合を持つ member</param>
    /// <returns>照合の完了</returns>
    /// <remarks>
    /// 式木: union への照合を書けない場所
    /// goto case: 書き換えたラベルに合わなくなる飛び先
    /// 要素を位置で照合しない pattern: 要素の型の変化が外に出る形
    /// </remarks>
    [Test]
    [Arguments("static Expression<Func<Pet, bool>> F() => p => p.Value is Cat;")]
    [Arguments(
        "static IQueryable<Pet> F(IQueryable<Pet> pets) => pets.Where(p => p.Value is Cat);"
    )]
    [Arguments(
        "static IQueryable<Pet> F(IQueryable<Pet> pets) => from p in pets where p.Value is Cat select p;"
    )]
    [Arguments(
        "static int F(Pet p) { switch (p.Value) { case Cat c: return 1; case Dog d: goto case null; case null: return 2; } return 0; }"
    )]
    [Arguments(
        "static object F(Pet p, int q) => (q, p.Value) switch { (1, Cat) => 1, var pair => pair };"
    )]
    [Arguments("static int F(Pet p, int q) => (q, q) switch { (1, 2) => 1, _ => 3 };")]
    [Arguments(
        "static object F(Pet p, int q) { switch ((p.Value, q)) { case (Cat, 1): return 1; case var pair: return pair; } }"
    )]
    [Arguments("static bool F(Pet p, int q) => (p.Value, q) is (Cat, _) or { Item1: Dog };")]
    [Arguments("static bool F(Pet p, int q) => (p.Value, q) is { Item1: Dog } or (Cat, _);")]
    [Arguments("static bool F(Pet? p) => p?.Value is Cat;")]
    [Arguments("static bool F(Pet p) => p.ToString() is \"a\";")]
    public async Task Matching_that_a_union_cannot_express_is_not_reported(string member)
    {
        await Assert.That(await ReportedIn(UnionMatchingSource.Use(member))).IsEmpty();
    }

    private static Task<IReadOnlyList<string>> ReportedIn(string source) =>
        CodeFixApplication.Reported(
            new FixSources(source, null),
            SpecifiedFixes.MigrateUnionMatching,
            UnionMatchingSource.Preview
        );
}
