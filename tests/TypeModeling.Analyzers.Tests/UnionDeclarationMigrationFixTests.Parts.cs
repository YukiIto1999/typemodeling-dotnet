using Microsoft.CodeAnalysis;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Analyzers.Tests;

/// <summary>他の partial の宣言の残る型の partial の保持と書き換えない型</summary>
public sealed partial class UnionDeclarationMigrationFixTests
{
    /// <summary>同じ文書の二つ目の宣言の残る型の partial の保持</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Second_part_in_the_same_document_keeps_partial()
    {
        using var workspace = new AdhocWorkspace();
        var (solution, ids) = Create(
            workspace.CurrentSolution,
            [
                Cases,
                """
                using System.Runtime.CompilerServices;

                namespace Probe;

                [Union]
                public partial struct Pet
                {
                    partial void Case(Cat value);
                    partial void Case(Dog value);
                }

                public partial struct Pet
                {
                    public bool IsCat() => Value is Cat;
                }
                """,
            ]
        );

        var migrated = await Migrate(solution, (await Reported(solution)).Single());

        await Assert
            .That((await migrated.GetDocument(ids[1])!.GetTextAsync()).ToString())
            .IsEqualTo(
                """
                using System.Runtime.CompilerServices;

                namespace Probe;

                public partial union Pet(Cat, Dog);

                public partial union Pet
                {
                    public bool IsCat() => Value is Cat;
                }
                """
            );
        await Assert.That(await Problems(migrated)).IsEmpty();
    }

    /// <summary>別の文書の同じ位置と同じ長さの宣言の残る型の partial の保持</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Second_part_at_the_same_position_of_another_document_keeps_partial()
    {
        const string first = """
            using System.Runtime.CompilerServices;

            [Union]
            public partial struct Pet
            {
                partial void Case(Probe.Cat value);
                partial void Case(Probe.Dog value);
            }
            """;
        const string second = """
            using System.Runtime.CompilerServices;

            [Local]
            public partial struct Pet
            {
                public bool IsCat() => Value is Probe.Cat;
                /* padding to the length  */
            }

            [System.AttributeUsage(System.AttributeTargets.Struct)]
            internal sealed class LocalAttribute : System.Attribute;
            """;
        using var workspace = new AdhocWorkspace();
        var (solution, ids) = Create(workspace.CurrentSolution, [Cases, first, second]);
        await Assert
            .That(first.LastIndexOf('}'))
            .IsEqualTo(second.IndexOf("}\n\n[", StringComparison.Ordinal));

        var migrated = await Migrate(solution, (await Reported(solution)).Single());

        await Assert
            .That((await migrated.GetDocument(ids[1])!.GetTextAsync()).ToString())
            .Contains("public partial union Pet(Probe.Cat, Probe.Dog);");
        await Assert.That(await Problems(migrated)).IsEmpty();
    }

    /// <summary>生成した member と共に利用者の書いた member が union 宣言の制約を破る型への報告の無さ</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Handwritten_instance_field_blocks_the_report()
    {
        using var workspace = new AdhocWorkspace();
        var (solution, _) = Create(
            workspace.CurrentSolution,
            [
                Cases,
                """
                using System.Runtime.CompilerServices;

                namespace Probe;

                [Union]
                public partial struct Pet
                {
                    private int count;
                    partial void Case(Cat value);
                    partial void Case(Dog value);
                    public int Count() => count++;
                }
                """,
            ]
        );

        await Assert.That(await Reported(solution)).IsEmpty();
    }
}
