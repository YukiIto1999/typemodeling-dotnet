using TypeModeling.Specification;
using static TypeModeling.Specification.Tests.Sample;
using Version = TypeModeling.Specification.LanguageVersion;

namespace TypeModeling.Specification.Tests;

/// <summary>移行の規則の破り方</summary>
internal static partial class Breaches
{
    private static IEnumerable<Breach> Migrations() =>
        UnmigratedForms()
            .Concat(RuntimeSpecificRetirements())
            .Concat(UnconnectedMigrations())
            .Concat(RetiredFormFixes());

    /// <summary>移行の無い形の変わり目の破り方</summary>
    /// <returns>破り方</returns>
    private static IEnumerable<Breach> UnmigratedForms()
    {
        yield return new(
            "形が変わる所に移行が無い",
            WithoutMigration(capability => capability),
            [
                nameof(MigrationRules.FormChangesHaveMigrations),
                nameof(MigrationRules.FormsReachTheNewestForm),
            ]
        );
    }

    /// <summary>ある実行時の最新の形へ着かない撤去した形の破り方</summary>
    /// <returns>破り方</returns>
    private static IEnumerable<Breach> RuntimeSpecificRetirements()
    {
        var runtimeForm = new Form(
            "runtime",
            "[Union] partial struct U : IUnion;",
            Version.CSharp73
        );
        var runtimeSpecific = new Migration(LibraryForm, runtimeForm, Migrating);
        var retiredToRuntimeForm = new RetiredForm(
            new(Retired, runtimeForm, new("Sample.Retire", "retire") { Fixes = [RetiredReport] }),
            RetiredReport,
            "1.1.0"
        );
        yield return new(
            "撤去した形が、ある実行時の C# 15 の形へ着かない",
            WithCapability(capability =>
                capability with
                {
                    Bands =
                    [
                        Whole(capability.Bands[0].Provision) with
                        {
                            Runtimes = [Runtime.NetStandard20, Runtime.Net10],
                        },
                        Whole(new Provision.ByLibrary(runtimeForm)) with
                        {
                            Runtimes = [Runtime.Net11],
                        },
                    ],
                    Migrations = [runtimeSpecific],
                    RetiredForms = [retiredToRuntimeForm],
                }
            ) with
            {
                Diagnostics =
                [
                    .. Model.Diagnostics,
                    new("SampleDiagnostics", "RetiredReport", RetiredReport),
                ],
                CodeFixes =
                [
                    .. Model.CodeFixes,
                    new("SampleCodeFixes", "Retiring", retiredToRuntimeForm.Migration.Fix),
                ],
            },
            [nameof(MigrationRules.FormsReachTheNewestForm)]
        );
    }

    /// <summary>帯に無い形への移行と移行の重なりの破り方</summary>
    /// <returns>破り方</returns>
    private static IEnumerable<Breach> UnconnectedMigrations()
    {
        yield return new(
            "移行が帯に無い形へ移る",
            WithCapability(capability =>
                capability with
                {
                    Migrations =
                    [
                        LibraryToLanguage,
                        LibraryToLanguage with
                        {
                            To = LanguageForm with { Id = "ghost" },
                        },
                    ],
                }
            ),
            [nameof(MigrationRules.MigrationsConnectKnownForms)]
        );
        yield return new(
            "移行が重なる",
            WithCapability(capability =>
                capability with
                {
                    Migrations = [LibraryToLanguage, LibraryToLanguage],
                }
            ),
            [nameof(MigrationRules.MigrationsConnectKnownForms)]
        );
    }

    /// <summary>撤去した形の code fix と診断の破り方</summary>
    /// <returns>破り方</returns>
    private static IEnumerable<Breach> RetiredFormFixes()
    {
        var unfixed = new RetiredForm(new(Retired, LibraryForm, Migrating), RetiredReport, "1.1.0");
        yield return new(
            "撤去した形の code fix がその診断を直さない",
            WithCapability(capability => capability with { RetiredForms = [unfixed] }) with
            {
                Diagnostics =
                [
                    .. Model.Diagnostics,
                    new("SampleDiagnostics", "RetiredReport", RetiredReport),
                ],
            },
            [nameof(MigrationRules.MigrationsConnectKnownForms)]
        );
        var warning = RetiredReport with { DefaultLevel = DiagnosticLevel.Warning };
        var warned = new RetiredForm(
            new(Retired, LibraryForm, new("Sample.Retire", "retire") { Fixes = [warning] }),
            warning,
            "1.1.0"
        );
        yield return new(
            "撤去した形の診断が Error でない",
            WithCapability(capability => capability with { RetiredForms = [warned] }) with
            {
                Diagnostics =
                [
                    .. Model.Diagnostics,
                    new("SampleDiagnostics", "RetiredReport", warning),
                ],
                CodeFixes =
                [
                    .. Model.CodeFixes,
                    new("SampleCodeFixes", "Retiring", warned.Migration.Fix),
                ],
            },
            [nameof(MigrationRules.MigrationsConnectKnownForms)]
        );
    }

    private static IEnumerable<Breach> MigrationExclusions()
    {
        yield return new(
            "移行の除外に理由が無い",
            WithCapability(capability =>
                capability with
                {
                    Migrations = [LibraryToLanguage with { Exclusions = [new("Split", " ")] }],
                }
            ),
            [nameof(MigrationRules.ExclusionsExplainThemselves)]
        );
        yield return new(
            "移行の除外の名前が重なる",
            WithCapability(capability =>
                capability with
                {
                    Migrations =
                    [
                        LibraryToLanguage with
                        {
                            Exclusions =
                            [
                                new("Split", "case 型の並びを置く宣言が決まらない"),
                                new("Split", "意味が変わる"),
                            ],
                        },
                    ],
                }
            ),
            [nameof(MigrationRules.ExclusionsExplainThemselves)]
        );
    }
}
