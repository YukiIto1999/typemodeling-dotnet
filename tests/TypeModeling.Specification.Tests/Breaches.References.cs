using TypeModeling.Specification;
using static TypeModeling.Specification.Tests.Sample;
using Version = TypeModeling.Specification.LanguageVersion;

namespace TypeModeling.Specification.Tests;

/// <summary>診断・code fix・節の規則の破り方</summary>
internal static partial class Breaches
{
    private static IEnumerable<Breach> Diagnostics()
    {
        yield return new(
            "能力が使う診断が一覧に無い",
            Model with { Diagnostics = [.. Model.Diagnostics.Where(entry => entry.Value != Enforcing)] },
            [nameof(ReferenceRules.DiagnosticsAreKnownAndUsed)]
        );
        yield return new(
            "どの能力も使わない診断がある",
            Model with { Diagnostics = [.. Model.Diagnostics, new("SampleDiagnostics", "RetiredReport", RetiredReport)] },
            [nameof(ReferenceRules.DiagnosticsAreKnownAndUsed)]
        );
        var removed = Enforcing with { Lifecycle = new Lifecycle.Removed("2.0.0") };
        yield return new(
            "廃止した診断を能力が使う",
            WithCapability(capability => capability with { Bands = [capability.Bands[0] with { Provision = new Provision.ByLibrary(LibraryForm) { EnforcedBy = [removed] } }, capability.Bands[1]] }) with
            {
                Diagnostics = [new("SampleDiagnostics", "Enforcing", removed), Model.Diagnostics[1]],
            },
            [nameof(ReferenceRules.DiagnosticsAreKnownAndUsed)]
        );
        yield return new("能力が使う code fix が一覧に無い", Model with { CodeFixes = [] }, [nameof(ReferenceRules.CodeFixesAreKnownAndUsed)]);
        yield return new(
            "どの能力も使わない code fix がある",
            Model with { CodeFixes = [.. Model.CodeFixes, new("SampleCodeFixes", "Other", Migrating with { Id = "Sample.Other" })] },
            [nameof(ReferenceRules.CodeFixesAreKnownAndUsed)]
        );
        var fixingNothing = Migrating with { Fixes = [] };
        yield return new(
            "code fix が直す診断が無い",
            WithCapability(capability => capability with { Migrations = [LibraryToLanguage with { Fix = fixingNothing }] }) with
            {
                CodeFixes = [new("SampleCodeFixes", "Migrating", fixingNothing)],
            },
            [nameof(ReferenceRules.CodeFixesAreKnownAndUsed), nameof(ReferenceRules.DiagnosticsAreKnownAndUsed)]
        );
    }

    private static IEnumerable<Breach> Sections()
    {
        yield return new(
            "能力が一覧に無い節を挙げる",
            WithCapability(capability => capability with { References = [new(Reference, "missing")] }),
            [nameof(ReferenceRules.SectionReferencesResolve), nameof(ReferenceRules.SectionsAreMappedOrExcluded)]
        );
        yield return new("節が能力にも除外にも無い", Model with { Exclusions = [] }, [nameof(ReferenceRules.SectionsAreMappedOrExcluded)]);
        yield return new(
            "能力に写る節を除外もする",
            Model with { Exclusions = [.. Model.Exclusions, new(Mapped, ExclusionKind.NotNormative, "対象外")] },
            [nameof(ReferenceRules.SectionsAreMappedOrExcluded)]
        );
        yield return new(
            "除外が重なる",
            Model with { Exclusions = [.. Model.Exclusions, new(Excluded, ExclusionKind.Declined, "別の理由")] },
            [nameof(ReferenceRules.SectionsAreMappedOrExcluded)]
        );
        yield return new("除外の理由が無い", Model with { Exclusions = [new(Excluded, ExclusionKind.NotNormative, "")] }, [nameof(ReferenceRules.SectionsAreMappedOrExcluded)]);
        yield return new(
            "文書の節の一覧が無い",
            Model with { Sections = new Dictionary<Source, SectionList?> { [Reference] = null } },
            [nameof(ReferenceRules.SectionReferencesResolve), nameof(ReferenceRules.SectionsAreMappedOrExcluded)]
        );
        yield return new(
            "文書の節の一覧が空",
            Model with { Sections = new Dictionary<Source, SectionList?> { [Reference] = Snapshot with { Anchors = [] } } },
            [nameof(ReferenceRules.SectionReferencesResolve), nameof(ReferenceRules.SectionsAreMappedOrExcluded)]
        );
        yield return new(
            "節の一覧に取得した版が無い",
            Model with { Sections = new Dictionary<Source, SectionList?> { [Reference] = Snapshot with { Revision = null } } },
            [nameof(ReferenceRules.SectionsAreMappedOrExcluded)]
        );
        yield return new(
            "節の一覧に取得した場所が無い",
            Model with { Sections = new Dictionary<Source, SectionList?> { [Reference] = SectionList.Parse("# revision: 1\nmapped\nexcluded") } },
            [nameof(ReferenceRules.SectionsAreMappedOrExcluded)]
        );
        yield return new(
            "節の anchor が重なる",
            Model with { Sections = new Dictionary<Source, SectionList?> { [Reference] = Snapshot with { Anchors = [.. Snapshot.Anchors, Mapped.Anchor] } } },
            [nameof(ReferenceRules.SectionsAreMappedOrExcluded)]
        );
    }
}
