using TypeModeling.Specification;
using static TypeModeling.Specification.Tests.Sample;
using Version = TypeModeling.Specification.LanguageVersion;

namespace TypeModeling.Specification.Tests;

/// <summary>診断と code fix の規則の破り方</summary>
internal static partial class Breaches
{
    private static IEnumerable<Breach> Diagnostics() =>
        DiagnosticReferences().Concat(CodeFixReferences());

    /// <summary>能力が使う診断の参照の破り方</summary>
    /// <returns>破り方</returns>
    private static IEnumerable<Breach> DiagnosticReferences()
    {
        yield return new(
            "能力が使う診断が一覧に無い",
            Model with
            {
                Diagnostics = [.. Model.Diagnostics.Where(entry => entry.Value != Enforcing)],
            },
            [nameof(ReferenceRules.DiagnosticsAreKnownAndUsed)]
        );
        yield return new(
            "どの能力も使わない診断がある",
            Model with
            {
                Diagnostics =
                [
                    .. Model.Diagnostics,
                    new("SampleDiagnostics", "RetiredReport", RetiredReport),
                ],
            },
            [nameof(ReferenceRules.DiagnosticsAreKnownAndUsed)]
        );
        var removed = Enforcing with { Lifecycle = new Lifecycle.Removed("2.0.0") };
        yield return new(
            "廃止した診断を能力が使う",
            WithCapability(capability =>
                capability with
                {
                    Bands =
                    [
                        capability.Bands[0] with
                        {
                            Provision = new Provision.ByLibrary(LibraryForm)
                            {
                                EnforcedBy = [removed],
                            },
                        },
                        capability.Bands[1],
                    ],
                }
            ) with
            {
                Diagnostics =
                [
                    new("SampleDiagnostics", "Enforcing", removed),
                    Model.Diagnostics[1],
                ],
            },
            [nameof(ReferenceRules.DiagnosticsAreKnownAndUsed)]
        );
    }

    /// <summary>能力が使う code fix の参照の破り方</summary>
    /// <returns>破り方</returns>
    private static IEnumerable<Breach> CodeFixReferences()
    {
        yield return new(
            "能力が使う code fix が一覧に無い",
            Model with
            {
                CodeFixes = [],
            },
            [nameof(ReferenceRules.CodeFixesAreKnownAndUsed)]
        );
        yield return new(
            "どの能力も使わない code fix がある",
            Model with
            {
                CodeFixes =
                [
                    .. Model.CodeFixes,
                    new("SampleCodeFixes", "Other", Migrating with { Id = "Sample.Other" }),
                ],
            },
            [nameof(ReferenceRules.CodeFixesAreKnownAndUsed)]
        );
        var fixingNothing = Migrating with { Fixes = [] };
        yield return new(
            "code fix が直す診断が無い",
            WithCapability(capability =>
                capability with
                {
                    Migrations = [LibraryToLanguage with { Fix = fixingNothing }],
                }
            ) with
            {
                CodeFixes = [new("SampleCodeFixes", "Migrating", fixingNothing)],
            },
            [
                nameof(ReferenceRules.CodeFixesAreKnownAndUsed),
                nameof(ReferenceRules.DiagnosticsAreKnownAndUsed),
            ]
        );
    }
}
