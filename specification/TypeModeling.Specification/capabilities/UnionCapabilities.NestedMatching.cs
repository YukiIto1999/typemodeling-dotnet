using static TypeModeling.Specification.LanguageVersion;

namespace TypeModeling.Specification;

/// <summary>入れ子の union の照合の能力</summary>
public static partial class UnionCapabilities
{
    /// <summary>入れ子の union の一つの pattern での照合</summary>
    public static readonly Capability NestedMatching = new("Union.NestedMatching")
    {
        Group = Group.Union,
        Aspect = Aspect.Matching,
        References =
        [
            Unions("union-matching"),
            Unions("property-pattern"),
            Unions("positional-pattern"),
            new(RustSources.Patterns, "r-patterns.tuple-struct"),
            new(
                FSharpSources.DiscriminatedUnions,
                "using-discriminated-unions-for-tree-data-structures"
            ),
        ],
        Semantics =
            "入れ子の union の値は一つの pattern で外側と内側の case を同時に照合し、網羅は入れ子の case の組で判定する。",
        Bands =
        [
            Spans.Between(
                CSharp73,
                CSharp14,
                new Provision.ByAlternative(
                    LayeredForm,
                    "外側の case を束縛してから内側の Value を別の switch で照合し、網羅は層ごとに判定する。",
                    "C# 15 より前の pattern は union を unwrap せず、{ Value: … } の入れ子は Roslyn 5.12 の 15 より前の版で error になる。"
                )
                {
                    EnforcedBy =
                    [
                        Diagnostics.UnionValuePatternBeforeCSharp15,
                        Diagnostics.ClosedSwitchNotExhaustive,
                    ],
                }
            ),
            Spans.Between(CSharp15, CSharp15, new Provision.ByLanguage(NestedPatternForm)),
        ],
        Migrations =
        [
            new(LayeredForm, NestedPatternForm, CodeFixes.MigrateNestedUnionMatching)
            {
                Exclusions =
                [
                    new(
                        "FallThroughLaterSection",
                        "内側に合わない値は、switch 文なら外側の switch を抜け、switch 式なら例外になり、外側の他の arm と節には進まない。一つの入れ子の pattern にすると、その値が外側の後の arm と節か、前に書いた default の節に合って意味が変わるので、それらがその値に合いうる層は書き換えない。"
                    ),
                    new(
                        "InnerConversion",
                        "内側の switch 式の arm の値は、内側の switch 式の型に変換してから外側の型に変換する。一つの入れ子の pattern にすると外側の型に直接変換するので、それで変わる値(long の arm と並ぶ int の値、default、型を省いた new)を arm に持つ層は書き換えない。"
                    ),
                    new(
                        "DirectiveInLayer",
                        "層の中の前処理の指示(#if と #endif など)は、層の構文を捨てると対の片方だけが残り compile できなくなる。code fix は前処理の指示を含む層を書き換えない。"
                    ),
                    new(
                        "UnwritableExpansion",
                        "層を展開した照合が error になる層は書き換えない。内側の節が他の節の局所変数を使う層は、展開した節の間で局所変数を共有できない。外側の前の arm が内側の値の一部を扱う層は、{ Pet: Cat } の後の Cat の arm のように、展開した arm に当たる値が残らないことがある。"
                    ),
                ],
            },
        ],
        Verifications = [Verification.Corpus],
    };

    private static Form LayeredForm =>
        new(
            "LayeredMatching",
            "result.Value switch { Ok<Pet> ok => ok.Value.Value switch { Cat c => …, Dog d => … }, Error e => … }(7.3 は switch 文の入れ子、C# 15 の union への照合に書き換えた層は .Value の無い層も)",
            CSharp73
        );

    private static Form NestedPatternForm =>
        new(
            "NestedUnionPattern",
            "result switch { Ok<Pet>(Cat c) => …, Ok<Pet>(Dog d) => …, Error e => … }",
            CSharp15
        );
}
