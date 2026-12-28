using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Corpus.Tests;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>TYPMOD306 が一つの入れ子の pattern にする層と層としない照合の境界</summary>
public sealed partial class NestedUnionMatchingFixTests
{
    /// <summary>内側の照合を外側の arm とラベルに移しても結果の変わらない層の書き換えと compile</summary>
    /// <param name="before">移行前の member</param>
    /// <param name="after">移行後の member</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments(
        "static int F(Party p) => p.Value switch { Owner o => o.Pet.Value switch { Cat => 1, Dog => 2, null => 3 }, _ => 7 };",
        "static int F(Party p) => p switch { Owner { Pet: Cat } => 1, Owner { Pet: Dog } => 2, Owner { Pet: { Value: null } } => 3, _ => 7 };"
    )]
    [Arguments(
        "static int F(Party p) => p.Value switch { Owner o => o.Pet.Value switch { Cat => 1, Dog => 2 }, Shop s => 5, null => 6 };",
        "static int F(Party p) => p switch { Owner { Pet: Cat } => 1, Owner { Pet: Dog } => 2, Shop s => 5, { Value: null } => 6 };"
    )]
    [Arguments(
        "static int F(Party p) => p switch { { Value: Owner o } => o.Pet switch { Cat c => 1, Dog d => 2 }, Shop s => 3 };",
        "static int F(Party p) => p switch { Owner { Pet: Cat c } => 1, Owner { Pet: Dog d } => 2, Shop s => 3 };"
    )]
    [Arguments(
        "static long F(Party p) => p.Value switch { Owner o => o.Pet.Value switch { Cat => 1, _ => 2 }, _ => 7L };",
        "static long F(Party p) => p switch { Owner { Pet: Cat } => 1, Owner { Pet: _ } => 2, _ => 7L };"
    )]
    [Arguments(
        "static object F(Party p) => p.Value switch { Owner o => o.Pet.Value switch { Cat => 1, _ => 2 }, _ => \"x\" };",
        "static object F(Party p) => p switch { Owner { Pet: Cat } => 1, Owner { Pet: _ } => 2, _ => \"x\" };"
    )]
    [Arguments(
        "static object F(Party p) => p.Value switch { Owner o => o.Pet.Value switch { Cat => 1, _ => throw new Exception() }, _ => \"x\" };",
        "static object F(Party p) => p switch { Owner { Pet: Cat } => 1, Owner { Pet: _ } => throw new Exception(), _ => \"x\" };"
    )]
    [Arguments(
        "static int F(Party p) { switch (p.Value) { default: return 9; case Owner o: switch (o.Pet.Value) { case Cat c: return 1; default: return 2; } } }",
        "static int F(Party p) { switch (p) { default: return 9; case Owner { Pet: Cat c }: return 1; case Owner: return 2; } }"
    )]
    [Arguments(
        "static int F(Party p) { switch (p.Value) { case Owner o: switch (o.Pet.Value) { case Cat c: return 1; } break; case null: return 8; } return 0; }",
        "static int F(Party p) { switch (p) { case Owner { Pet: Cat c }: return 1; case { Value: null }: return 8; } return 0; }"
    )]
    [Arguments(
        "static int F(Party p) { switch (p) { case Owner o: switch (o.Pet) { case Cat c: return 1; } break; case { Value: Shop }: return 8; } return 0; }",
        "static int F(Party p) { switch (p) { case Owner { Pet: Cat c }: return 1; case { Value: Shop }: return 8; } return 0; }"
    )]
    [Arguments(
        "static int F(Party p) { switch (p) { case Owner o: switch (o.Pet) { case Cat: case Dog: return 1; } break; case Shop s: return 8; } return 0; }",
        "static int F(Party p) { switch (p) { case Owner { Pet: Cat }: case Owner { Pet: Dog }: return 1; case Shop s: return 8; } return 0; }"
    )]
    [Arguments(
        "static int F(House h) => h switch { Owner { Pet: Cat } => 0, Owner o => o.Pet switch { Cat => 1, _ => 2 }, Keeper k => k.Pet switch { Cat => 3, _ => 4 } };",
        "static int F(House h) => h switch { Owner { Pet: Cat } => 0, Owner o => o.Pet switch { Cat => 1, _ => 2 }, Keeper(Cat) => 3, Keeper(_) => 4 };"
    )]
    [Arguments(
        "static int F(Labeled l) { switch (l) { case Tagged t: switch (t.Number) { case\"x\": return 1; case{ }when l.GetHashCode() > 1: return 2; } break; case Shop s: return 8; } return 0; }",
        "static int F(Labeled l) { switch (l) { case Tagged(\"x\"): return 1; case Tagged({ }) when l.GetHashCode() > 1: return 2; case Shop s: return 8; } return 0; }"
    )]
    public async Task Layer_that_keeps_its_result_becomes_nested_patterns(
        string before,
        string after
    )
    {
        await Verify(before, after);
    }

    /// <summary>内側の照合を外側へ移すと結果か compile の可否の変わる照合への報告の無さ</summary>
    /// <param name="member">照合を持つ member</param>
    /// <returns>照合の完了</returns>
    /// <remarks>
    /// 内側の覆わない値の外側の後の arm か default の節への進行
    /// 内側の型への変換で変わる arm の値
    /// 全ての値を覆う節の後の内側の default のラベルのエラー
    /// 外側の変数でない値への内側の照合
    /// union の Deconstruct の値で分かれる位置の pattern
    /// 層の前の arm の扱う内側の値
    /// 内側の節の間で共有する局所変数
    /// </remarks>
    [Test]
    [Arguments(
        "static int F(Party p) => p.Value switch { Owner o => o.Pet.Value switch { Cat => 1, Dog => 2 }, _ => 7 };"
    )]
    [Arguments(
        "static int F(Party p) => p.Value switch { Owner o => o.Pet.Value switch { Cat => 1 }, Shop s => 5, null => 6, object => 7 };"
    )]
    [Arguments(
        "static object F(Party p) => p.Value switch { Owner o => o.Pet.Value switch { Cat => 1, _ => 2L }, _ => \"x\" };"
    )]
    [Arguments(
        "static object F(Party p) => p.Value switch { Owner o => o.Pet.Value switch { Cat => 1, _ => default }, _ => \"x\" };"
    )]
    [Arguments(
        "static object F(Party p) => p.Value switch { Owner o => o.Pet.Value switch { Cat c => c, _ => new() }, _ => \"x\" };"
    )]
    [Arguments(
        "static int F(Party p) { switch (p.Value) { default: return 9; case Owner o: switch (o.Pet.Value) { case Cat c: return 1; } break; } return 0; }"
    )]
    [Arguments(
        "static int F(Party p) { switch (p.Value) { case Shop s: default: return 9; case Owner o: switch (o.Pet.Value) { case Cat c: return 1; } break; } return 0; }"
    )]
    [Arguments(
        "static int F(Party p) { switch (p.Value) { case Owner o: switch (o.Pet.Value) { case Cat c: return 1; } break; default: return 9; } return 0; }"
    )]
    [Arguments(
        "static int F(Party p) { switch (p.Value) { case Owner o: switch (o.Pet.Value) { case Cat c: return 1; } break; case IEquatable<Owner> e: return 9; } return 0; }"
    )]
    [Arguments(
        "static int F(Party p) { switch (p) { case Owner o: switch (o.Pet) { case Cat c: return 1; case Dog d: return 2; case null: return 3; default: return 4; } case null: return 8; } return 0; }"
    )]
    [Arguments(
        "static int F(Party p) { switch (p) { case Owner o: switch (o.Pet) { case Cat: case Dog: return o.Name.Length; } break; case Shop s: return 8; } return 0; }"
    )]
    [Arguments(
        "static int F(Party p) { switch (p) { case Owner o: switch (o.Pet) { case Cat c: goto default; default: return 1; } case Shop s: return 8; } return 0; }"
    )]
    [Arguments(
        "static int F(Party p) { switch (p) { case Owner o: switch (o.Pet) { case Cat c: break; } return 1; case Shop s: return 8; } return 0; }"
    )]
    [Arguments(
        "static int F(Party p) { switch (p) { case Owner o when o.Name == \"a\": switch (o.Pet) { case Cat c: return 1; } break; case Shop s: return 8; } return 0; }"
    )]
    [Arguments(
        "static int F(Party p, Owner q) => p switch { Owner o => q.Pet switch { Cat c => 1, Dog d => 2 }, Shop s => 3 };"
    )]
    [Arguments(
        "static int F(Party p) => p switch { Owner o when o.Name == \"a\" => o.Pet switch { Cat c => 1, Dog d => 2 }, Owner o => 4, Shop s => 3 };"
    )]
    [Arguments(
        "static int F(Load l) { switch (l) { case Crate c: switch (c.Bits) { case (true, _): return 1; } break; default: return 9; } return 0; }"
    )]
    [Arguments(
        "static int F(Party p) => p switch { Owner { Pet: Cat } => 0, Owner o => o.Pet switch { Cat => 1, Dog => 2 }, Shop s => 3 };"
    )]
    [Arguments(
        "static int F(Party p) { switch (p) { case Owner o: switch (o.Pet) { case Cat: int x = 1; return x; case Dog: x = 2; return x; } break; case Shop s: return 8; } return 0; }"
    )]
    public async Task Layer_that_would_change_its_result_is_not_reported(string member)
    {
        await Assert.That(await ReportedIn(member)).IsEmpty();
    }

    private static Task Verify(string before, string after) =>
        Verify(before, after, UnionMatchingSource.Preview);

    private static async Task Verify(string before, string after, FixEnvironment environment)
    {
        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(UnionMatchingSource.Use(before), null),
            SpecifiedFixes.MigrateNestedUnionMatching,
            environment
        );

        await Assert.That(failure).IsNull();
        await Assert.That(migrated!.Source).IsEqualTo(UnionMatchingSource.Use(after));
        await Assert.That(FixCompilation.Errors(environment, migrated)).IsEmpty();
    }

    private static Task<IReadOnlyList<string>> ReportedIn(string member) =>
        CodeFixApplication.Reported(
            new FixSources(UnionMatchingSource.Use(member), null),
            SpecifiedFixes.MigrateNestedUnionMatching,
            UnionMatchingSource.Preview
        );
}
