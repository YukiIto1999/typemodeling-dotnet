using TypeModeling.Specification;
using static TypeModeling.Specification.Tests.Sample;
using Version = TypeModeling.Specification.LanguageVersion;

namespace TypeModeling.Specification.Tests;

/// <summary>説明の規則の破り方</summary>
internal static partial class Breaches
{
    private static IEnumerable<Breach> Explanations() =>
        ReferenceExplanations().Concat(ProvisionExplanations()).Concat(PlansAndVerifications());

    /// <summary>意味の一文と参照の節とライブラリ独自の理由の破り方</summary>
    /// <returns>破り方</returns>
    private static IEnumerable<Breach> ReferenceExplanations()
    {
        yield return new(
            "意味の一文が無い",
            WithCapability(capability => capability with { Semantics = " " }),
            [nameof(CompletenessRules.DeviationsExplainThemselves)]
        );
        yield return new(
            "参照の節もライブラリ独自の理由も無い",
            WithCapability(capability => capability with { References = [] }) with
            {
                Exclusions =
                [
                    new(Excluded, ExclusionKind.NotNormative, "対象外"),
                    new(Mapped, ExclusionKind.NotNormative, "対象外"),
                ],
            },
            [nameof(CompletenessRules.DeviationsExplainThemselves)]
        );
        yield return new(
            "参照の節とライブラリ独自の理由の両方がある",
            WithCapability(capability => capability with { LibraryRationale = "独自" }),
            [nameof(CompletenessRules.DeviationsExplainThemselves)]
        );
    }

    /// <summary>代わりの形の差と提供できない理由の破り方</summary>
    /// <returns>破り方</returns>
    private static IEnumerable<Breach> ProvisionExplanations()
    {
        yield return new(
            "代わりの形の差が無い",
            WithCapability(capability =>
                capability with
                {
                    Bands =
                    [
                        capability.Bands[0] with
                        {
                            Provision = new Provision.ByAlternative(LibraryForm, "", "理由")
                            {
                                EnforcedBy = [Enforcing],
                            },
                        },
                        capability.Bands[1],
                    ],
                }
            ),
            [nameof(CompletenessRules.DeviationsExplainThemselves)]
        );
        yield return new(
            "提供できない理由が無い",
            WithoutMigration(capability =>
                capability with
                {
                    Bands =
                    [
                        Whole(
                            new Provision.Impossible(
                                "",
                                new Detection.ReportedBy(LibraryForm, Enforcing)
                            )
                        ),
                    ],
                }
            ),
            [nameof(CompletenessRules.DeviationsExplainThemselves)]
        );
    }

    /// <summary>予定の形と検査の種類の破り方</summary>
    /// <returns>破り方</returns>
    private static IEnumerable<Breach> PlansAndVerifications()
    {
        yield return new(
            "予定の形が対応の範囲の中にある",
            WithCapability(capability =>
                capability with
                {
                    Planned = new(LanguageForm with { Id = "planned" }, Version.CSharp15, "提案"),
                }
            ),
            [nameof(CompletenessRules.PlannedFormsLieBeyondTheSupportRange)]
        );
        yield return new(
            "予定の形の確度が無い",
            WithCapability(capability =>
                capability with
                {
                    Planned = new(
                        new("planned", "closed enum E { A }", Version.CSharp16),
                        Version.CSharp16,
                        ""
                    ),
                }
            ),
            [nameof(CompletenessRules.PlannedFormsLieBeyondTheSupportRange)]
        );
        yield return new(
            "検査の種類が無い",
            WithCapability(capability => capability with { Verifications = [] }),
            [nameof(CompletenessRules.CapabilitiesNameTheirVerification)]
        );
        yield return new(
            "検査の種類が重なる",
            WithCapability(capability =>
                capability with
                {
                    Verifications = [Verification.Corpus, Verification.Corpus],
                }
            ),
            [nameof(CompletenessRules.CapabilitiesNameTheirVerification)]
        );
    }
}
