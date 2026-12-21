using TypeModeling.Specification;
using static TypeModeling.Specification.Tests.Sample;
using Version = TypeModeling.Specification.LanguageVersion;

namespace TypeModeling.Specification.Tests;

/// <summary>一覧と ID の規則の破り方</summary>
internal static partial class Breaches
{
    private static IEnumerable<Breach> Catalog()
    {
        yield return new(
            "能力が無い",
            Model with { Capabilities = [] },
            [
                nameof(CompletenessRules.CatalogIsPopulated),
                nameof(ReferenceRules.DiagnosticsAreKnownAndUsed),
                nameof(ReferenceRules.CodeFixesAreKnownAndUsed),
                nameof(ReferenceRules.SectionsAreMappedOrExcluded),
            ]
        );
        yield return new(
            "能力の ID が field の名前と違う",
            Model with { Capabilities = [new("UnionCapabilities", "Declaration", Declaration with { Id = "Union.Other" })] },
            [nameof(CompletenessRules.IdentifiersFollowTheirPlace)]
        );
        yield return new(
            "能力の置き場が群と違う",
            Model with { Capabilities = [new("ResultCapabilities", "Declaration", Declaration)] },
            [nameof(CompletenessRules.IdentifiersFollowTheirPlace)]
        );
        var misnamed = Enforcing with { Id = "TYPMOD9X1" };
        yield return new(
            "診断の ID が TYPMOD と 3 桁の数字でない",
            WithCapability(capability => capability with { Bands = [Whole(new Provision.ByLibrary(LibraryForm) { EnforcedBy = [misnamed] })], Migrations = [] }) with
            {
                Diagnostics = [new("SampleDiagnostics", "Enforcing", misnamed)],
                CodeFixes = [],
            },
            [nameof(CompletenessRules.IdentifiersFollowTheirPlace)]
        );
        yield return new("能力の ID が重なる", Model with { Capabilities = [Place(Declaration), Place(Declaration)] }, [nameof(CompletenessRules.IdentifiersAreUnique)]);
        yield return new(
            "診断の ID が重なる",
            Model with { Diagnostics = [.. Model.Diagnostics, new("SampleDiagnostics", "Other", Enforcing with { Title = "other" })] },
            [nameof(CompletenessRules.IdentifiersAreUnique), nameof(ReferenceRules.DiagnosticsAreKnownAndUsed)]
        );
        yield return new(
            "違う形が同じ ID を持つ",
            WithCapability(capability =>
                capability with
                {
                    Bands = [capability.Bands[0], new(Version.CSharp15, Version.CSharp15, new Provision.ByLanguage(LanguageForm with { Id = LibraryForm.Id }))],
                    Migrations = [new(LibraryForm, LanguageForm with { Id = LibraryForm.Id }, Migrating)],
                }
            ),
            [nameof(CompletenessRules.IdentifiersAreUnique), nameof(MigrationRules.MigrationsConnectKnownForms)]
        );
    }
}
