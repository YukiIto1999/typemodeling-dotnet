using TypeModeling.Specification;
using static TypeModeling.Specification.Tests.Sample;
using Version = TypeModeling.Specification.LanguageVersion;

namespace TypeModeling.Specification.Tests;

/// <summary>移行の規則の破り方</summary>
internal static partial class Breaches
{
    private static IEnumerable<Breach> Migrations()
    {
        yield return new(
            "形が変わる所に移行が無い",
            WithoutMigration(capability => capability),
            [nameof(MigrationRules.FormChangesHaveMigrations), nameof(MigrationRules.FormsReachTheNewestForm)]
        );
        var runtimeForm = new Form("runtime", "[Union] partial struct U : IUnion;", Version.CSharp73);
        var runtimeSpecific = new Migration(LibraryForm, runtimeForm, Migrating);
        var retiredToRuntimeForm = new RetiredForm(new(Retired, runtimeForm, new("Sample.Retire", "retire") { Fixes = [Notice] }), Notice, "1.1.0");
        yield return new(
            "廃止を予告中の形が、ある実行時の C# 15 の形へ着かない",
            WithCapability(capability =>
                capability with
                {
                    Bands =
                    [
                        Whole(capability.Bands[0].Provision) with { Runtimes = [Runtime.NetStandard20, Runtime.Net10] },
                        Whole(new Provision.ByLibrary(runtimeForm)) with { Runtimes = [Runtime.Net11] },
                    ],
                    Migrations = [runtimeSpecific],
                    RetiredForms = [retiredToRuntimeForm],
                }
            ) with
            {
                Diagnostics = [.. Model.Diagnostics, new("SampleDiagnostics", "Notice", Notice)],
                CodeFixes = [.. Model.CodeFixes, new("SampleCodeFixes", "Retiring", retiredToRuntimeForm.Migration.Fix)],
            },
            [nameof(MigrationRules.FormsReachTheNewestForm)]
        );
        yield return new(
            "移行が帯に無い形へ移る",
            WithCapability(capability => capability with { Migrations = [LibraryToLanguage, LibraryToLanguage with { To = LanguageForm with { Id = "ghost" } }] }),
            [nameof(MigrationRules.MigrationsConnectKnownForms)]
        );
        yield return new(
            "移行が重なる",
            WithCapability(capability => capability with { Migrations = [LibraryToLanguage, LibraryToLanguage] }),
            [nameof(MigrationRules.MigrationsConnectKnownForms)]
        );
        var unfixed = new RetiredForm(new(Retired, LibraryForm, Migrating), Notice, "1.1.0");
        yield return new(
            "廃止を予告中の形の code fix が予告の診断を直さない",
            WithCapability(capability => capability with { RetiredForms = [unfixed] }) with
            {
                Diagnostics = [.. Model.Diagnostics, new("SampleDiagnostics", "Notice", Notice)],
            },
            [nameof(MigrationRules.MigrationsConnectKnownForms)]
        );
    }

    private static IEnumerable<Breach> MigrationExclusions()
    {
        yield return new(
            "移行の除外に理由が無い",
            WithCapability(capability => capability with { Migrations = [LibraryToLanguage with { Exclusions = [new("Split", " ")] }] }),
            [nameof(MigrationRules.ExclusionsExplainThemselves)]
        );
        yield return new(
            "移行の除外の名前が重なる",
            WithCapability(capability =>
                capability with
                {
                    Migrations = [LibraryToLanguage with { Exclusions = [new("Split", "case 型の並びを置く宣言が決まらない"), new("Split", "意味が変わる")] }],
                }
            ),
            [nameof(MigrationRules.ExclusionsExplainThemselves)]
        );
    }
}
