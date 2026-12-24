namespace TypeModeling.Specification;

/// <summary>値オブジェクトの等価・順序・単位の能力</summary>
public static partial class ValueObjectCapabilities
{
    /// <summary>基底値による等価</summary>
    public static readonly Capability Equality = new("ValueObject.Equality")
    {
        Group = Group.ValueObject,
        Aspect = Aspect.RuntimeBehavior,
        References =
        [
            new SectionRef(FSharpSources.Records, "differences-between-records-and-classes"),
            Comparisons.Behavior,
            Comparisons.Trait,
        ],
        Semantics =
            "値オブジェクトは型と基底値(複数 field では全ての field)が等しいときに等しく、hash は等価と一致し、== と != は Equals と一致する",
        Bands = Spans.Everywhere(new Provision.ByLibrary(EqualityForm)),
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    /// <summary>基底値による順序</summary>
    public static readonly Capability Ordering = new("ValueObject.Ordering")
    {
        Group = Group.ValueObject,
        Aspect = Aspect.RuntimeBehavior,
        References =
        [
            new SectionRef(FSharpSources.DiscriminatedUnions, "common-attributes"),
            Comparisons.Behavior,
            Comparisons.Trait,
        ],
        Semantics =
            "比較を求めた値オブジェクトは基底値の順序(複数 field では Parse の引数の順の辞書式の順序)で並び、順序は等価と一致し、<、<=、>、>= は CompareTo と一致する",
        Bands = Spans.Everywhere(
            new Provision.ByLibrary(OrderingForm)
            {
                EnforcedBy = [Diagnostics.ComparableWithoutOrder],
            }
        ),
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    /// <summary>単位付きの数</summary>
    public static readonly Capability UnitOfMeasure = new("ValueObject.UnitOfMeasure")
    {
        Group = Group.ValueObject,
        Aspect = Aspect.Declaration,
        References =
        [
            new SectionRef(FSharpSources.UnitsOfMeasure, "units-of-measure"),
            new SectionRef(FSharpSources.UnitsOfMeasure, "syntax"),
            new SectionRef(FSharpSources.UnitsOfMeasure, "remarks"),
            new SectionRef(
                FSharpSources.UnitsOfMeasure,
                "primitive-types-supporting-units-of-measure"
            ),
            new SectionRef(FSharpSources.UnitsOfMeasure, "units-at-runtime"),
            new SectionRef(FSharpSources.UnitsOfMeasure, "conversions"),
            new SectionRef(FSharpSources.UnitsOfMeasure, "pre-defined-units-of-measure"),
        ],
        Semantics =
            "数の値に単位を付け、単位の合わない演算を compile の時に拒み、単位を外す変換は明示する",
        Bands = Spans.Everywhere(
            new Provision.ByAlternative(
                QuantityForm,
                "単位ごとに一つの型を宣言する。同じ単位の加減、無次元の数との乗除、同じ単位どうしの商は generator が作るが、単位の積と商と冪の式は導かず、別の単位の型への演算子は手で書く。単位は実行時にも型として残る。SI の単位の型は TypeModeling が持たず、利用者が宣言する",
                "C# の型の体系に、単位を型引数に取る数の型と、単位の式の等式と推論が無い"
            )
            {
                EnforcedBy = [Diagnostics.QuantityOverNonNumber],
            }
        ),
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    /// <summary>単位について generic な関数と型</summary>
    public static readonly Capability GenericUnits = new("ValueObject.GenericUnits")
    {
        Group = Group.ValueObject,
        Aspect = Aspect.Declaration,
        References =
        [
            new SectionRef(FSharpSources.UnitsOfMeasure, "using-generic-units"),
            new SectionRef(
                FSharpSources.UnitsOfMeasure,
                "creating-collection-types-with-generic-units"
            ),
        ],
        Semantics = "関数と型は単位を引数に取り、引数の単位から結果の単位を推論する",
        Bands = Spans.Everywhere(
            new Provision.Impossible(
                "C# の generic は単位の式を型引数に取れず、単位の積と商を推論しない。単位ごとの [Quantity] の型と、その型ごとの多重定義で書く",
                new Detection.Unwritable(
                    "float<'u> に当たる、単位の変数を持つ数の型を書く構文が無い"
                )
            )
        ),
        Verifications = [Verification.Corpus],
    };

    private static Form EqualityForm =>
        new(
            "ValueEquality",
            "a == b、a.Equals(b)。generator が IEquatable<T>、Equals、GetHashCode、==、!= を基底値か全ての field で作る",
            LanguageVersion.CSharp73
        );

    private static Form OrderingForm =>
        new(
            "ComparableValueObject",
            "[ValueObject, Comparable] public sealed partial class Version { … }。generator が IComparable<T>、CompareTo、<、<=、>、>= を基底値か field の辞書式で作る",
            LanguageVersion.CSharp73
        );

    private static Form QuantityForm =>
        new(
            "Quantity",
            "[ValueObject, Quantity] public readonly partial struct Meters { public static Result<Meters, LengthError> Parse(double value) … }。meters.Value で単位を外す",
            LanguageVersion.CSharp73
        );
}
