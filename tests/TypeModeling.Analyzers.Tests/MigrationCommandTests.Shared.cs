using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Analyzers.Tests;

/// <summary>複数の target framework の project のように同じ file を持つ project での書き換え</summary>
public sealed partial class MigrationCommandTests
{
    private static readonly string[] Migrations =
    [
        "TYPMOD301",
        "TYPMOD302",
        "TYPMOD303",
        "TYPMOD306",
        "TYPMOD307",
        "TYPMOD308",
        "TYPMOD325",
    ];

    /// <summary>全ての project が C# 15 なら同じ file の全てが同じ文章に移ること</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task File_shared_by_projects_is_migrated_once()
    {
        var migrated = await RunAsync(
            [Domain, Use],
            Migrations,
            LanguageVersion.Preview,
            LanguageVersion.Preview
        );

        await Assert.That(migrated.Problems).IsEmpty();
        await Assert.That(migrated.Remaining).IsEmpty();
        await Assert
            .That(string.Join("\n", migrated.Sources))
            .IsEqualTo(string.Join("\n", MigratedDomain, MigratedUse, MigratedDomain, MigratedUse));
    }

    /// <summary>一方の project の版に無い構文へは書き換えず両方の版にある record へは書き換えること</summary>
    /// <param name="older">もう一方の project の言語の版</param>
    /// <param name="hasRecord">版の record の有無</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments(LanguageVersion.CSharp14, true)]
    [Arguments(LanguageVersion.CSharp8, false)]
    public async Task File_shared_with_an_older_project_keeps_what_the_older_project_compiles(
        LanguageVersion older,
        bool hasRecord
    )
    {
        const string cat = """
            [Equatable]
            public sealed partial class Cat
            {
                public Cat(string name) { Name = name; }
                public string Name { get; }
            }
            """;
        var domain = hasRecord
            ? Domain.Replace(
                cat,
                "public sealed record Cat(string Name);",
                StringComparison.Ordinal
            )
            : Domain;

        var migrated = await RunAsync([Domain, Use], Migrations, LanguageVersion.Preview, older);

        await Assert
            .That(string.Join("\n", migrated.Sources))
            .IsEqualTo(string.Join("\n", domain, Use, domain, Use));
    }
}
