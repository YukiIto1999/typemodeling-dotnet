namespace TypeModeling.Specification;

/// <summary>代数的データ型の不変性・等価・順序の能力</summary>
public static partial class DataTypeShapeCapabilities
{
    /// <summary>case の型の不変</summary>
    public static readonly Capability Immutability = new("DataTypeShape.Immutability")
    {
        Group = Group.DataTypeShape,
        Aspect = Aspect.DeclarationConstraint,
        References =
        [
            new SectionRef(FSharpSources.Records, "creating-records-by-using-record-expressions"),
        ],
        Semantics = "case の値は作った後に変わらず、別の値は複製と更新で新しく作る",
        Bands = Spans.Everywhere(
            new Provision.ByLibrary(ImmutableCaseForm)
            {
                EnforcedBy = [Diagnostics.CaseTypeMutable],
            }
        ),
        Verifications = [Verification.Corpus],
    };

    /// <summary>構造の等価</summary>
    public static readonly Capability StructuralEquality = new("DataTypeShape.StructuralEquality")
    {
        Group = Group.DataTypeShape,
        Aspect = Aspect.RuntimeBehavior,
        References =
        [
            new SectionRef(FSharpSources.Records, "differences-between-records-and-classes"),
            new SectionRef(RustSources.Patterns, "r-patterns.const.structural-equality"),
            new SectionRef(RustSources.Patterns, "r-patterns.const.aggregate"),
            Comparisons.Behavior,
            Comparisons.Trait,
        ],
        Semantics =
            "二つの値は同じ case で、全ての member が構造で等しいときに等しく、hash は等価と一致し、== と != は Equals と一致する",
        Bands =
        [
            Spans.Between(
                LanguageVersion.CSharp73,
                LanguageVersion.CSharp8,
                new Provision.ByLibrary(EquatableClassForm)
                {
                    EnforcedBy = [Diagnostics.EquatableMemberByReference],
                }
            ),
            Spans.Between(
                LanguageVersion.CSharp9,
                LanguageVersion.CSharp15,
                new Provision.ByLibrary(RecordForm)
                {
                    EnforcedBy = [Diagnostics.CaseEqualityByReference],
                }
            ),
        ],
        Migrations =
        [
            new Migration(EquatableClassForm, RecordForm, CodeFixes.MigrateEquatableClass)
            {
                Exclusions = [RecordChangesMeaning],
            },
        ],
        CodeFixes = [CodeFixes.AddSequenceEquality],
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    /// <summary>位置引数の record にすると等価・表示・複製か compile の結果が変わる [Equatable] の class と閉じた class の階層</summary>
    private static MigrationExclusion RecordChangesMeaning =>
        new(
            "ChangesMeaning",
            "record の等価は instance の field の全てを比べ、表示は位置引数の property を先に並べ、with 式は位置引数の property を写すので、それと合わない [Equatable] の class は書き換えると等価、表示、複製か compile の結果が変わる。"
                + "位置引数にならない状態(private の field、初期化子や set を持つ property)、手書きの Equals と等値演算子、record が合成する member と同じ名前の member(EqualityContract、PrintMembers、Deconstruct、Clone)、accessor に付けた属性、基底の member を隠す property、instance の event、引数を同じ型の property に順に代入するだけでないコンストラクタ、状態の property より前に宣言した公開の property のどれかを持つ class、閉じた class でない基底の class を持つ class、複数の宣言に分けた class(他の generator や道具の出力した宣言を含む)がそれに当たる。"
                + "閉じた class の階層は record と class を混ぜられないので、全ての case がそれに当たらない [Equatable] の class で、閉じた class 自身が状態も公開の property も手書きの Equals も持たないときだけ、一度に書き換える。"
                + "code fix は、それ以外を書き換えない(TYPMOD325 を報告しない)。"
        );

    /// <summary>構造の順序</summary>
    public static readonly Capability StructuralOrdering = new("DataTypeShape.StructuralOrdering")
    {
        Group = Group.DataTypeShape,
        Aspect = Aspect.RuntimeBehavior,
        References =
        [
            new SectionRef(FSharpSources.DiscriminatedUnions, "common-attributes"),
            Comparisons.Behavior,
            Comparisons.Trait,
        ],
        Semantics =
            "値は case の宣言の順で並び、同じ case では member の宣言の順の辞書式で並び、順序は等価と一致し、<、<=、>、>= は CompareTo と一致する",
        Bands = Spans.Everywhere(
            new Provision.ByLibrary(ComparableForm)
            {
                EnforcedBy = [Diagnostics.ComparableWithoutOrder],
            }
        ),
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    private static Form ImmutableCaseForm =>
        new(
            "ReadOnlyMembers",
            "public sealed class Circle : Shape { public double Radius { get; } }。9 から record の位置引数と init も同じ形。set と書き込める field は 030 の警告",
            LanguageVersion.CSharp73
        );

    private static Form EquatableClassForm =>
        new(
            "EquatableClass",
            "[Equatable] public sealed partial class Circle : Shape { public double Radius { get; } }。generator が IEquatable<T>、Equals、GetHashCode、==、!=、ToString と With の method を member の宣言の順で作る",
            LanguageVersion.CSharp73
        );

    private static Form RecordForm =>
        new(
            "Record",
            "public sealed record Circle(double Radius) : Shape;",
            LanguageVersion.CSharp9
        );

    private static Form ComparableForm =>
        new(
            "ComparableType",
            "[Comparable] public abstract partial record Shape { … }、[Comparable] public sealed partial class Circle { … }。generator が IComparable<T>、CompareTo、<、<=、>、>= を作る。閉じた型では入れ子の case の宣言の順、union では case の並びの順を使う",
            LanguageVersion.CSharp73
        );
}
