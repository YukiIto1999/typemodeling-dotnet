using static TypeModeling.Specification.ExclusionKind;

namespace TypeModeling.Specification;

/// <summary>C# の提案の文書でどの能力にも写さない節</summary>
public static class CSharpProposalExclusions
{
    /// <summary>union の提案の導入・要約・動機・未決の問い</summary>
    public static readonly IReadOnlyList<Exclusion> Unions =
    [
        .. Excluding.Sections(
            CSharpSources.Unions,
            NotNormative,
            "文書の導入と要約で、規範は詳細の設計の節が書く。",
            "unions",
            "summary"
        ),
        .. Excluding.Sections(
            CSharpSources.Unions,
            NotNormative,
            "提案の動機で、規範でない。",
            "motivation"
        ),
        .. Excluding.Sections(
            CSharpSources.Unions,
            NotNormative,
            "未決の問いの見出しと、決まっていない問いの一覧で、規範でない。決まった問いの節は能力に写す。",
            "open-questions",
            "other-questions"
        ),
    ];

    /// <summary>閉じた class の提案の要約・動機・欠点・代案・任意の機能・未決の問い</summary>
    public static readonly IReadOnlyList<Exclusion> ClosedHierarchies =
    [
        .. Excluding.Sections(
            CSharpSources.ClosedHierarchies,
            NotNormative,
            "提案の要約で、規範は詳細の設計の節が書く。",
            "summary"
        ),
        .. Excluding.Sections(
            CSharpSources.ClosedHierarchies,
            NotNormative,
            "提案の動機、欠点、代案で、規範でない。",
            "motivation",
            "drawbacks",
            "alternatives"
        ),
        .. Excluding.Sections(
            CSharpSources.ClosedHierarchies,
            NotNormative,
            "閉じた interface の検討で、C# 15 に入っていない。",
            "optional-features"
        ),
        .. Excluding.Sections(
            CSharpSources.ClosedHierarchies,
            NotNormative,
            "未決の問いの見出しで、問いを持たない。",
            "open-questions"
        ),
    ];

    /// <summary>閉じた enum の提案の要約・動機・欠点・代案・未決の問い</summary>
    public static readonly IReadOnlyList<Exclusion> ClosedEnums =
    [
        .. Excluding.Sections(
            CSharpSources.ClosedEnums,
            NotNormative,
            "提案の要約で、規範は詳細の設計の節が書く。",
            "summary"
        ),
        .. Excluding.Sections(
            CSharpSources.ClosedEnums,
            NotNormative,
            "提案の動機、欠点、代案で、規範でない。",
            "motivation",
            "drawbacks",
            "alternatives"
        ),
        .. Excluding.Sections(
            CSharpSources.ClosedEnums,
            NotNormative,
            "IL での強制と [Flags] の閉じた enum を問う未決の問いで、規範でない。",
            "open-questions"
        ),
    ];
}
