using TypeModeling.Specification;
using static TypeModeling.Specification.Tests.Sample;

namespace TypeModeling.Specification.Tests;

/// <summary>節の規則の破り方</summary>
internal static partial class Breaches
{
    private static IEnumerable<Breach> Sections() =>
        SectionReferences()
            .Concat(SectionExclusions())
            .Concat(MissingSectionLists())
            .Concat(IncompleteSectionLists());

    /// <summary>節の参照と節の写りの破り方</summary>
    /// <returns>破り方</returns>
    private static IEnumerable<Breach> SectionReferences()
    {
        yield return new(
            "能力が一覧に無い節を挙げる",
            WithCapability(capability =>
                capability with
                {
                    References = [new(Reference, "missing")],
                }
            ),
            [
                nameof(ReferenceRules.SectionReferencesResolve),
                nameof(ReferenceRules.SectionsAreMappedOrExcluded),
            ]
        );
        yield return new(
            "節が能力にも除外にも無い",
            Model with
            {
                Exclusions = [],
            },
            [nameof(ReferenceRules.SectionsAreMappedOrExcluded)]
        );
    }

    /// <summary>節の除外の破り方</summary>
    /// <returns>破り方</returns>
    private static IEnumerable<Breach> SectionExclusions()
    {
        yield return new(
            "能力に写る節を除外もする",
            Model with
            {
                Exclusions =
                [
                    .. Model.Exclusions,
                    new(Mapped, ExclusionKind.NotNormative, "対象外"),
                ],
            },
            [nameof(ReferenceRules.SectionsAreMappedOrExcluded)]
        );
        yield return new(
            "除外が重なる",
            Model with
            {
                Exclusions =
                [
                    .. Model.Exclusions,
                    new(Excluded, ExclusionKind.Declined, "別の理由"),
                ],
            },
            [nameof(ReferenceRules.SectionsAreMappedOrExcluded)]
        );
        yield return new(
            "除外の理由が無い",
            Model with
            {
                Exclusions = [new(Excluded, ExclusionKind.NotNormative, "")],
            },
            [nameof(ReferenceRules.SectionsAreMappedOrExcluded)]
        );
    }

    /// <summary>文書の節の一覧の欠落の破り方</summary>
    /// <returns>破り方</returns>
    private static IEnumerable<Breach> MissingSectionLists()
    {
        yield return new(
            "文書の節の一覧が無い",
            Model with
            {
                Sections = new Dictionary<Source, SectionList?> { [Reference] = null },
            },
            [
                nameof(ReferenceRules.SectionReferencesResolve),
                nameof(ReferenceRules.SectionsAreMappedOrExcluded),
            ]
        );
        yield return new(
            "文書の節の一覧が空",
            Model with
            {
                Sections = new Dictionary<Source, SectionList?>
                {
                    [Reference] = Snapshot with { Anchors = [] },
                },
            },
            [
                nameof(ReferenceRules.SectionReferencesResolve),
                nameof(ReferenceRules.SectionsAreMappedOrExcluded),
            ]
        );
    }

    /// <summary>節の一覧の取得した版と場所と anchor の破り方</summary>
    /// <returns>破り方</returns>
    private static IEnumerable<Breach> IncompleteSectionLists()
    {
        yield return new(
            "節の一覧に取得した版が無い",
            Model with
            {
                Sections = new Dictionary<Source, SectionList?>
                {
                    [Reference] = Snapshot with { Revision = null },
                },
            },
            [nameof(ReferenceRules.SectionsAreMappedOrExcluded)]
        );
        yield return new(
            "節の一覧に取得した場所が無い",
            Model with
            {
                Sections = new Dictionary<Source, SectionList?>
                {
                    [Reference] = SectionList.Parse("# revision: 1\nmapped\nexcluded"),
                },
            },
            [nameof(ReferenceRules.SectionsAreMappedOrExcluded)]
        );
        yield return new(
            "節の anchor が重なる",
            Model with
            {
                Sections = new Dictionary<Source, SectionList?>
                {
                    [Reference] = Snapshot with { Anchors = [.. Snapshot.Anchors, Mapped.Anchor] },
                },
            },
            [nameof(ReferenceRules.SectionsAreMappedOrExcluded)]
        );
    }
}
