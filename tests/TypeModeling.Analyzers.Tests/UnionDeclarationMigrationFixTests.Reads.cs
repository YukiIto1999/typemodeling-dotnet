using Microsoft.CodeAnalysis;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Analyzers.Tests;

/// <summary>値型の case を持つ型に生成した HasValue と TryGetValue の利用の書き換え</summary>
public sealed partial class UnionDeclarationMigrationFixTests
{
    private const string Boxing = """
        using System.Runtime.CompilerServices;

        namespace Probe;

        [Union]
        public partial struct Pet
        {
            partial void Case(Cat value);
            partial void Case((int Age, string Name) value);
            partial void Case(int value);
        }
        """;

    /// <summary>一つの is に書ける利用の否定と括弧を含む照合への書き換え</summary>
    /// <param name="before">書き換え前の式</param>
    /// <param name="after">書き換え後の式</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments("pet.HasValue", "pet is not null")]
    [Arguments("!pet.HasValue", "pet is null")]
    [Arguments("pet.HasValue == true", "(pet is not null) == true")]
    [Arguments("!!pet.HasValue", "!(pet is null)")]
    [Arguments("pet.HasValue!", "(pet is not null)!")]
    [Arguments("pet.HasValue.Equals(true)", "(pet is not null).Equals(true)")]
    [Arguments("(bool)pet.HasValue", "(bool)(pet is not null)")]
    [Arguments("pet.HasValue is true", "(pet is not null) is true")]
    [Arguments(
        "pet.HasValue switch { true => true, _ => false }",
        "(pet is not null) switch { true => true, _ => false }"
    )]
    [Arguments("pet.HasValue ? true : false", "pet is not null ? true : false")]
    [Arguments("pet.TryGetValue(out Cat _) ? true : false", "(pet is Cat) ? true : false")]
    [Arguments("!pet.TryGetValue(out Cat _) ? true : false", "(pet is not Cat) ? true : false")]
    [Arguments(
        "true && pet.TryGetValue(out Cat _) ? true : false",
        "true && pet is Cat ? true : false"
    )]
    [Arguments(
        "pet.TryGetValue(out Cat? cat) ? cat.Equals(pet) : false",
        "pet is Cat cat ? cat.Equals(pet) : false"
    )]
    [Arguments(
        "bool.Parse(\"true\") ? pet.TryGetValue(out Cat _) : false",
        "bool.Parse(\"true\") ? pet is Cat : false"
    )]
    [Arguments("pet.TryGetValue(out int n) && n > 1", "pet is int n && n > 1")]
    [Arguments("!pet.TryGetValue(out int n) || n > 1", "pet is not int n || n > 1")]
    [Arguments("pet.TryGetValue(out Cat _)", "pet is Cat")]
    [Arguments(
        "pet.TryGetValue(out Cat? cat) && cat.Equals(pet)",
        "pet is Cat cat && cat.Equals(pet)"
    )]
    public async Task Reads_that_fit_one_pattern_become_a_match(string before, string after)
    {
        using var workspace = new AdhocWorkspace();
        var (solution, ids) = Create(workspace.CurrentSolution, [Cases, Boxing, Use(before)]);
        var migrated = await Migrate(solution, (await Reported(solution)).Single());

        await Assert
            .That((await migrated.GetDocument(ids[2])!.GetTextAsync()).ToString())
            .IsEqualTo(Use(after));
        await Assert
            .That((await migrated.GetDocument(ids[1])!.GetTextAsync()).ToString())
            .IsEqualTo(
                """
                using System.Runtime.CompilerServices;

                namespace Probe;

                public union Pet(Cat, (int Age, string Name), int);
                """
            );
        await Assert.That(await Problems(migrated)).IsEmpty();
    }

    /// <summary>一つの is に書けない利用の保持と利用のある member だけの宣言への記述</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Reads_that_do_not_fit_a_pattern_keep_their_member_in_the_declaration()
    {
        const string reads =
            "nameof(pet.HasValue).Length > 99 || pet.TryGetValue(out (int Age, string Name) named) && named.Age > 1 || (pet.TryGetValue(out Cat? cat) ? cat : cat) is null";
        using var workspace = new AdhocWorkspace();
        var (solution, ids) = Create(workspace.CurrentSolution, [Cases, Boxing, Use(reads)]);
        var migrated = await Migrate(solution, (await Reported(solution)).Single());

        await Assert
            .That((await migrated.GetDocument(ids[2])!.GetTextAsync()).ToString())
            .IsEqualTo(Use(reads));
        await Assert
            .That((await migrated.GetDocument(ids[1])!.GetTextAsync()).ToString())
            .IsEqualTo(
                """
                using System.Runtime.CompilerServices;

                namespace Probe;

                public union Pet(Cat, (int Age, string Name), int)
                {
                    public bool HasValue => Value is not null;

                    public bool TryGetValue(out Cat? value)
                    {
                        if (Value is Cat matched)
                        {
                            value = matched;
                            return true;
                        }

                        value = default;
                        return false;
                    }

                    public bool TryGetValue(out (int Age, string Name) value)
                    {
                        if (Value is global::System.ValueTuple<int, string> matched)
                        {
                            value = matched;
                            return true;
                        }

                        value = default;
                        return false;
                    }
                }
                """
            );
        await Assert.That(await Problems(migrated)).IsEmpty();
    }

    private static string Use(string expression) => $$"""
        namespace Probe;

        public static class Use
        {
            public static bool Holds(Pet pet) => {{expression}};
        }
        """;
}
