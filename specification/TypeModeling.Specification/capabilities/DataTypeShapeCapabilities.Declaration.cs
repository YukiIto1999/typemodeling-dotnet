namespace TypeModeling.Specification;

/// <summary>代数的データ型の宣言から生成する member・非網羅・入れ子の case の能力</summary>
public static partial class DataTypeShapeCapabilities
{
    /// <summary>属性による実装の生成</summary>
    public static readonly Capability Derivation = new("DataTypeShape.Derivation")
    {
        Group = Group.DataTypeShape,
        Aspect = Aspect.Declaration,
        References =
        [
            new SectionRef(RustSources.Derive, "r-attributes.derive"),
            new SectionRef(RustSources.Derive, "r-attributes.derive.intro"),
            new SectionRef(RustSources.Derive, "r-attributes.derive.syntax"),
            new SectionRef(RustSources.Derive, "r-attributes.derive.allowed-positions"),
            new SectionRef(RustSources.Derive, "r-attributes.derive.duplicates"),
            new SectionRef(RustSources.Derive, "r-attributes.derive.stdlib"),
            new SectionRef(RustSources.Derive, "r-attributes.derive.built-in"),
            new SectionRef(
                RustSources.Derive,
                "r-attributes.derive.built-in-automatically_derived"
            ),
            new SectionRef(RustSources.Derive, "r-attributes.derive.behavior"),
            new SectionRef(RustSources.Derive, "r-attributes.derive.automatically_derived"),
            new SectionRef(RustSources.Derive, "r-attributes.derive.automatically_derived.intro"),
            new SectionRef(RustSources.Derive, "r-attributes.derive.automatically_derived.syntax"),
            new SectionRef(
                RustSources.Derive,
                "r-attributes.derive.automatically_derived.allowed-positions"
            ),
            new SectionRef(
                RustSources.Derive,
                "r-attributes.derive.automatically_derived.duplicates"
            ),
            new SectionRef(
                RustSources.Derive,
                "r-attributes.derive.automatically_derived.behavior"
            ),
        ],
        Semantics =
            "型の宣言に付けた属性が、等価、hash、順序、表示などの実装を宣言から生成し、生成した実装は生成物の印を持つ",
        Bands = Spans.Everywhere(
            new Provision.ByAlternative(
                DerivationForm,
                "生成するのは等価と hash、順序、表示の ToString に限り、Clone、Copy、Default は生成しない。型は partial で、属性は一つの型に一度だけ付く",
                "C# に所有と move が無いので不変の値は共有で足り、複製の実装が要らない。参照型の default は null で、union の default は TYPMOD015 が禁じるので、既定の値の生成は意味を持たない"
            )
            {
                EnforcedBy =
                [
                    Diagnostics.ComparableWithoutOrder,
                    Diagnostics.EquatableMemberByReference,
                ],
            }
        ),
        Verifications = [Verification.Corpus],
    };

    /// <summary>後から case と member を足せる型</summary>
    public static readonly Capability NonExhaustive = new("DataTypeShape.NonExhaustive")
    {
        Group = Group.DataTypeShape,
        Aspect = Aspect.ExhaustivenessAndReachability,
        References =
        [
            new SectionRef(RustSources.TypeSystemAttributes, "r-attributes.type-system"),
            new SectionRef(RustSources.TypeSystemAttributes, "r-attributes.type-system.intro"),
            new SectionRef(
                RustSources.TypeSystemAttributes,
                "r-attributes.type-system.non_exhaustive"
            ),
            new SectionRef(
                RustSources.TypeSystemAttributes,
                "r-attributes.type-system.non_exhaustive.intro"
            ),
            new SectionRef(
                RustSources.TypeSystemAttributes,
                "r-attributes.type-system.non_exhaustive.allowed-positions"
            ),
            new SectionRef(
                RustSources.TypeSystemAttributes,
                "r-attributes.type-system.non_exhaustive.syntax"
            ),
            new SectionRef(
                RustSources.TypeSystemAttributes,
                "r-attributes.type-system.non_exhaustive.same-crate"
            ),
            new SectionRef(
                RustSources.TypeSystemAttributes,
                "r-attributes.type-system.non_exhaustive.external-crate"
            ),
            new SectionRef(
                RustSources.TypeSystemAttributes,
                "r-attributes.type-system.non_exhaustive.construction"
            ),
            new SectionRef(
                RustSources.TypeSystemAttributes,
                "r-attributes.type-system.non_exhaustive.match"
            ),
        ],
        Semantics =
            "後から case か member を足せると宣言した型は、定義の外で網羅の照合に残りの arm を要り、定義の外で構築できない",
        Bands = Spans.Everywhere(
            new Provision.ByLibrary(NonExhaustiveForm)
            {
                EnforcedBy =
                [
                    Diagnostics.NonExhaustiveMatchWithoutRemainder,
                    Diagnostics.NonExhaustiveConstruction,
                ],
            }
        ),
        Verifications = [Verification.Corpus],
    };

    /// <summary>case を閉じた型の入れ子に宣言すること</summary>
    public static readonly Capability NestedCases = new("DataTypeShape.NestedCases")
    {
        Group = Group.DataTypeShape,
        Aspect = Aspect.Declaration,
        References =
        [
            new SectionRef(FSharpSources.DiscriminatedUnions, "syntax"),
            new SectionRef(
                FSharpSources.DiscriminatedUnions,
                "using-discriminated-unions-instead-of-object-hierarchies"
            ),
            new SectionRef(FSharpSources.DiscriminatedUnions, "common-attributes"),
        ],
        Semantics = "case は型の宣言の中に名前と payload で並べ、型の名前で修飾して参照する",
        Bands = Spans.Everywhere(
            new Provision.ByLibrary(NestedCaseForm)
            {
                EnforcedBy = [Diagnostics.NestedCaseNotCompletable],
            }
        ),
        Verifications = [Verification.Corpus],
    };

    private static Form DerivationForm =>
        new(
            "GenerationAttributes",
            "[Equatable, Comparable] public sealed partial class Point { … }。生成した member は [GeneratedCode] を持つ",
            LanguageVersion.CSharp73
        );

    private static Form NonExhaustiveForm =>
        new(
            "NonExhaustiveAttribute",
            "[Closed, NonExhaustive] public abstract class Event、[Closed, NonExhaustive] public enum Level と [NonExhaustive] public sealed class Options。定義した assembly の外では、照合に event switch { …, _ => … } の残りの arm が要り、Options を new、with、Deconstruct で構築も分解もできない",
            LanguageVersion.CSharp73
        );

    private static Form NestedCaseForm =>
        new(
            "NestedPartialCase",
            "閉じた型の中の public partial class Circle { public double Radius { get; } }(9 から public partial record Circle(double Radius);)。generator が sealed と閉じた型への基底を補い、Shape.Circle と参照する",
            LanguageVersion.CSharp73
        );
}
