namespace TypeModeling.Specification;

/// <summary>代数的データ型の不変性、等価、順序の能力</summary>
public static partial class DataTypeShapeCapabilities
{
    /// <summary>case の型の不変</summary>
    public static readonly Capability Immutability = new("DataTypeShape.Immutability")
    {
        Group = Group.DataTypeShape,
        Aspect = Aspect.DeclarationConstraint,
        References = [new SectionRef(FSharpSources.Records, "creating-records-by-using-record-expressions")],
        Semantics = "case の値は作った後に変わらず、別の値は複製と更新で新しく作る",
        Bands = Spans.Everywhere(new Provision.ByLibrary(ImmutableCaseForm) { EnforcedBy = [Diagnostics.CaseTypeMutable] }),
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
        Semantics = "二つの値は同じ case で、全ての member が構造で等しいときに等しく、hash は等価と一致し、== と != は Equals と一致する",
        Bands =
        [
            Spans.Between(
                LanguageVersion.CSharp73,
                LanguageVersion.CSharp8,
                new Provision.ByLibrary(EquatableClassForm) { EnforcedBy = [Diagnostics.EquatableMemberByReference] }
            ),
            Spans.Between(
                LanguageVersion.CSharp9,
                LanguageVersion.CSharp15,
                new Provision.ByLibrary(RecordForm) { EnforcedBy = [Diagnostics.CaseEqualityByReference] }
            ),
        ],
        Migrations = [new Migration(EquatableClassForm, RecordForm, CodeFixes.MigrateEquatableClass)],
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    /// <summary>構造の順序</summary>
    public static readonly Capability StructuralOrdering = new("DataTypeShape.StructuralOrdering")
    {
        Group = Group.DataTypeShape,
        Aspect = Aspect.RuntimeBehavior,
        References = [new SectionRef(FSharpSources.DiscriminatedUnions, "common-attributes"), Comparisons.Behavior, Comparisons.Trait],
        Semantics = "値は case の宣言の順で並び、同じ case では member の宣言の順の辞書式で並び、順序は等価と一致し、<、<=、>、>= は CompareTo と一致する",
        Bands = Spans.Everywhere(new Provision.ByLibrary(ComparableForm) { EnforcedBy = [Diagnostics.ComparableWithoutOrder] }),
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

    private static Form RecordForm => new("Record", "public sealed record Circle(double Radius) : Shape;", LanguageVersion.CSharp9);

    private static Form ComparableForm =>
        new(
            "ComparableType",
            "[Comparable] public abstract partial record Shape { … }、[Comparable] public sealed partial class Circle { … }。generator が IComparable<T>、CompareTo、<、<=、>、>= を作る。閉じた型では入れ子の case の宣言の順、union では case の並びの順を使う",
            LanguageVersion.CSharp73
        );
}
