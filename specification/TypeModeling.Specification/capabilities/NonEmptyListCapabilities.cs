namespace TypeModeling.Specification;

/// <summary>空でない列の能力</summary>
public static partial class NonEmptyListCapabilities
{
    /// <summary>空でない列の型と空でないことに依る取り出し</summary>
    public static readonly Capability Declaration = new("NonEmptyList.Declaration")
    {
        Group = Group.NonEmptyList,
        Aspect = Aspect.Api,
        LibraryRationale =
            "F# と Rust の標準は空でない列の型を持たない。空でないことを型で表し、先頭と末尾の取り出しを失敗しない操作にする",
        Semantics = "NonEmptyList<T> は要素を一つ以上持つ不変の列で、先頭と末尾の要素を常に返す",
        Bands = Spans.Everywhere(new Provision.ByLibrary(TypeForm)),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>先頭と残りからの構築</summary>
    public static readonly Capability Construction = new("NonEmptyList.Construction")
    {
        Group = Group.NonEmptyList,
        Aspect = Aspect.ConstructionAndConversion,
        LibraryRationale =
            "空でないことを構築の引数の形で保証する。先頭を別の引数に取るので、空の列を渡す書き方が無い",
        Semantics = "先頭の要素と残りの要素の列から、その順の空でない列を作る",
        Bands = Spans.Everywhere(new Provision.ByLibrary(CreateForm)),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>任意の列からの検証付きの構築</summary>
    public static readonly Capability FromSequence = new("NonEmptyList.FromSequence")
    {
        Group = Group.NonEmptyList,
        Aspect = Aspect.ConstructionAndConversion,
        LibraryRationale =
            "要素の数が実行時に決まる列を、空かどうかを一度だけ確かめて空でない列にする。確かめた後は型が空でないことを運ぶ",
        Semantics = "列が空なら null を返し、空でなければ同じ要素の空でない列を返す",
        Bands =
        [
            Spans.Between(
                LanguageVersion.CSharp73,
                LanguageVersion.CSharp73,
                new Provision.ByAlternative(
                    FromSequenceForm,
                    "戻り値の型が null を取りうることを表さず、null の確かめ忘れを警告しない",
                    "C# 7.3 は nullable 参照型の注釈を読まない"
                )
            ),
            Spans.Between(
                LanguageVersion.CSharp8,
                LanguageVersion.CSharp15,
                new Provision.ByLibrary(FromSequenceForm)
            ),
        ],
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>list pattern による照合</summary>
    public static readonly Capability ListPattern = new("NonEmptyList.ListPattern")
    {
        Group = Group.NonEmptyList,
        Aspect = Aspect.Matching,
        References =
        [
            new SectionRef(FSharpSources.PatternMatching, "list-pattern"),
            new SectionRef(RustSources.Patterns, "r-patterns.slice"),
            new SectionRef(RustSources.Patterns, "r-patterns.slice.syntax"),
            new SectionRef(RustSources.Patterns, "r-patterns.slice.intro"),
            new SectionRef(RustSources.Patterns, "r-patterns.slice.refutable-slice"),
            new SectionRef(RustSources.Patterns, "r-patterns.rest.intro"),
        ],
        Semantics =
            "列を要素の位置ごとの pattern と残りの pattern で照合し、要素の数の全ての場合を挙げた照合は網羅になる",
        Bands =
        [
            .. Spans.LanguageLacks(
                LanguageVersion.CSharp73,
                LanguageVersion.CSharp11,
                ListPatternForm,
                "list pattern が無い"
            ),
            Spans.Between(
                LanguageVersion.CSharp11,
                LanguageVersion.CSharp15,
                new Provision.ByLibrary(ListPatternForm)
                {
                    EnforcedBy = [Diagnostics.ClosedSwitchNotExhaustive],
                }
            ),
        ],
        Verifications = [Verification.Corpus],
    };

    /// <summary>先頭と残りへの分解</summary>
    public static readonly Capability Deconstruction = new("NonEmptyList.Deconstruction")
    {
        Group = Group.NonEmptyList,
        Aspect = Aspect.Matching,
        References = [new SectionRef(FSharpSources.PatternMatching, "cons-pattern")],
        Semantics = "空でない列を先頭の要素と残りの列に分け、どちらも必ず束縛する",
        Bands = Spans.Everywhere(new Provision.ByLibrary(DeconstructForm)),
        Verifications = [Verification.RuntimeLaws, Verification.Corpus],
    };

    /// <summary>要素の列による等価</summary>
    public static readonly Capability Equality = new("NonEmptyList.Equality")
    {
        Group = Group.NonEmptyList,
        Aspect = Aspect.RuntimeBehavior,
        References = [new SectionRef(RustSources.Patterns, "r-patterns.const.builtin-aggregate")],
        Semantics =
            "二つの列は同じ数の要素を持ち、位置ごとの要素が等しいときに等しく、hash は等価と一致する",
        Bands = Spans.Everywhere(new Provision.ByLibrary(EqualityForm)),
        Verifications = [Verification.RuntimeLaws],
    };

    private static Form TypeForm =>
        new(
            "NonEmptyList",
            "NonEmptyList<T> : IReadOnlyList<T>, IEquatable<NonEmptyList<T>>。Head、Tail(IReadOnlyList<T>)、Last、Count、this[int]、Select、Concat を持つ",
            LanguageVersion.CSharp73
        );

    private static Form CreateForm =>
        new(
            "Create",
            "NonEmptyList.Create(1, 2, 3)。署名は Create<T>(T head, params T[] tail)",
            LanguageVersion.CSharp73
        );

    private static Form FromSequenceForm =>
        new(
            "FromSequence",
            "var list = NonEmptyList.FromSequence(items); if (list is null) { … }。戻り値は NonEmptyList<T>?",
            LanguageVersion.CSharp73
        );

    private static Form ListPatternForm =>
        new(
            "ListPattern",
            "list switch { [var only] => …, [var head, .., var last] => … }。TYPMOD101 が Count が 0 の場合を起こりえないとして CS8509 を抑止する。netstandard2.0 では list pattern が求める System.Index を利用側の polyfill で補う",
            LanguageVersion.CSharp11
        );

    private static Form DeconstructForm =>
        new(
            "Deconstruct",
            "var (head, tail) = list;。Deconstruct(out T head, out IReadOnlyList<T> tail) を持つ",
            LanguageVersion.CSharp73
        );

    private static Form EqualityForm =>
        new(
            "Equality",
            "left == right、left.Equals(right)。== と != は要素の列で比べる",
            LanguageVersion.CSharp73
        );
}
