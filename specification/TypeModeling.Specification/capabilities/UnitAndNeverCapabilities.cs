namespace TypeModeling.Specification;

/// <summary>Unit と Never の能力</summary>
public static partial class UnitAndNeverCapabilities
{
    /// <summary>値が一つだけの型</summary>
    public static readonly Capability Unit = new("UnitAndNever.Unit")
    {
        Group = Group.UnitAndNever,
        Aspect = Aspect.Api,
        LibraryRationale =
            "F# の unit と Rust の () に当たる型が C# に無い。void は型引数に置けないので、値を返さない成功を Result<Unit, E> と書くために要る",
        Semantics = "Unit は値を一つだけ持つ型で、その値どうしは常に等しい",
        Bands = Spans.Everywhere(new Provision.ByLibrary(UnitForm)),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>値を持たない型</summary>
    public static readonly Capability Never = new("UnitAndNever.Never")
    {
        Group = Group.UnitAndNever,
        Aspect = Aspect.Declaration,
        References =
        [
            new SectionRef(RustSources.NeverType, "r-type.never"),
            new SectionRef(RustSources.NeverType, "r-type.never.intro"),
            new SectionRef(RustSources.NeverType, "r-type.never.syntax"),
            new SectionRef(RustSources.Enumerations, "r-items.enum.empty"),
            new SectionRef(RustSources.Enumerations, "r-items.enum.empty.intro"),
            new SectionRef(RustSources.Enumerations, "r-items.enum.empty.uninhabited"),
        ],
        Semantics = "Never は値を一つも持たない型で、その型の値を作る式は完了しない",
        Bands = Spans.Everywhere(
            new Provision.ByAlternative(
                NeverForm,
                "Never は型引数と引数の型に置く名前で、式の型にはならない。null、default、cast による値は 029 が禁じ、private コンストラクタは呼ぶと例外を投げる",
                "C# に値を持たない bottom 型が無く、参照型の型は常に null を値に持つ"
            )
            {
                EnforcedBy = [Diagnostics.NeverValueCreated],
            }
        ),
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    /// <summary>Never から任意の型への変換</summary>
    public static readonly Capability Absurd = new("UnitAndNever.Absurd")
    {
        Group = Group.UnitAndNever,
        Aspect = Aspect.ConstructionAndConversion,
        References = [new SectionRef(RustSources.NeverType, "r-type.never.coercion")],
        Semantics = "Never の型の式は任意の型へ変換できる",
        Bands = Spans.Everywhere(
            new Provision.ByAlternative(
                AbsurdForm,
                "暗黙の変換でなく、Absurd<T>() の明示の呼び出しが要る。完了しない式は throw 式で書く",
                "C# は利用者の型から任意の型引数の型への暗黙の変換を宣言できない"
            )
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    private static Form UnitForm =>
        new(
            "Unit",
            "Result<Unit, SaveError> Save() => … Unit.Value …。Unit は readonly struct で == は常に true",
            LanguageVersion.CSharp73
        );

    private static Form NeverForm =>
        new(
            "Never",
            "Result<Order, Never>、Option<Never>。Never は public コンストラクタを持たない sealed class",
            LanguageVersion.CSharp73
        );

    private static Form AbsurdForm =>
        new(
            "Absurd",
            "failed.Error.Absurd<int>()。Never の instance method で、呼べる値が無いので本体は到達しない",
            LanguageVersion.CSharp73
        );
}
