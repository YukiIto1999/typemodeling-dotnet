namespace TypeModeling.Specification;

/// <summary>Option と組み合わせ子の能力</summary>
/// <remarks>
/// Option: case 型 Some と None を持つ struct の union で Result と同じ形と名前の約束を持つ型
/// struct のための F# の option と voption の両方への当たり
/// 既定値: None
/// </remarks>
public static partial class OptionCapabilities
{
    /// <summary>値が有るか無いかのどちらか一方を持つ型</summary>
    public static readonly Capability Type = new("Option.Type")
    {
        Group = Group.Option,
        Aspect = Aspect.Declaration,
        References =
        [
            Rust("variant.None"),
            Rust("variant.Some"),
            Options("options"),
            ValueOptions("value-options"),
            ValueOptions("definition"),
            CSharp("union-types"),
        ],
        Semantics = "Option<T> は値を持つ Some<T> か、値を持たない None のどちらか一方の値である。",
        Bands = Library(
            "OptionType",
            "public readonly struct Option<T> : IUnion, IEquatable<Option<T>>, IComparable<Option<T>>; public readonly record struct Some<T>(T Value); public readonly record struct None;"
        ),
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    /// <summary>case の値からの構築</summary>
    public static readonly Capability Construction = new("Option.Construction")
    {
        Group = Group.Option,
        Aspect = Aspect.ConstructionAndConversion,
        References =
        [
            Rust("impl-From%3CT%3E-for-Option%3CT%3E"),
            Options("remarks"),
            Options("option-properties-and-methods"),
            CSharp("union-creation-members"),
            CSharp("union-conversions"),
        ],
        Semantics =
            "Some は値から値を持つ Option を、None は値を持たない Option を作り、case の値は Option へ暗黙に変換できる。"
            + "Some の型は値だけから Option に決まるので、組み合わせの method をそのまま続けられ、一方が Some で他方が None の条件式と lambda の戻り値の型も推論できる。",
        Bands = Library(
            "CaseConversion",
            "public static Option<T> Some<T>(T value); public static None None { get; } "
                + "Option<int> found = Option.Some(42); Option<int> missing = Option.None;"
        ),
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    /// <summary>case の照合</summary>
    public static readonly Capability Matching = new("Option.Matching")
    {
        Group = Group.Option,
        Aspect = Aspect.Matching,
        References =
        [
            Rust("method.is_some"),
            Rust("method.is_none"),
            .. FSharp("isSome"),
            .. FSharp("isNone"),
            Options("using-options"),
            ValueOptions("using-value-options"),
            CSharp("union-matching"),
        ],
        Semantics =
            "Option の照合は持つ case の値に pattern を当て、Some と None の二つの arm で網羅になる。",
        Bands =
        [
            Spans.Between(
                LanguageVersion.CSharp73,
                LanguageVersion.CSharp14,
                new Provision.ByLibrary(ValueMatching)
                {
                    EnforcedBy =
                    [
                        Diagnostics.UnionTypePatternBeforeCSharp15,
                        Diagnostics.UnionValuePatternBeforeCSharp15,
                    ],
                }
            ),
            Spans.Between(
                LanguageVersion.CSharp15,
                LanguageVersion.CSharp15,
                new Provision.ByLanguage(UnionMatching)
            ),
        ],
        Migrations = [new(ValueMatching, UnionMatching, CodeFixes.MigrateUnionMatching)],
        Verifications = [Verification.Corpus],
    };

    /// <summary>boxing しない case の取り出し</summary>
    public static readonly Capability CaseAccess = new("Option.CaseAccess")
    {
        Group = Group.Option,
        Aspect = Aspect.RuntimeBehavior,
        References =
        [
            CSharp("value-property"),
            CSharp("non-boxing-access-members"),
            CSharp("the-non-boxing-union-access-pattern"),
            CSharp("trygetvalue-and-nullable-analysis"),
        ],
        Semantics =
            "Some の値は、Some を持つことを確かめる問い合わせでだけ取り出せ、確かめずに取り出す経路は無い。",
        Bands = Library(
            "TryGetValue",
            "public bool HasValue { get; } public bool TryGetValue(out Some<T> value); public bool TryGetValue(out None value); "
                + "HasValue は Value が null でないことを表し、既定値も None を持つので常に true。"
                + "if (found.TryGetValue(out Some<int> some)) { Use(some.Value); } // (Some<int>)found.Value は TYPMOD016",
            Diagnostics.ResultValueCast
        ),
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    /// <summary>既定値は None</summary>
    public static readonly Capability DefaultState = new("Option.DefaultState")
    {
        Group = Group.Option,
        Aspect = Aspect.RuntimeBehavior,
        References =
        [
            Rust("impl-Default-for-Option%3CT%3E"),
            ValueOptions("definition"),
            CSharp("well-formedness"),
        ],
        Semantics = "Option の既定値は None で、default と引数なしの構築も case を持つ値を作る。",
        Bands = Library(
            "DefaultIsNone",
            "Option<int> missing = default; // missing.Value は None で、missing == Option.None。TYPMOD015 は Option に当たらない"
        ),
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    private static Form ValueMatching =>
        new(
            "ValueMatching",
            "switch (found.Value) { case Some<int> some: return some.Value; case None _: return 0; default: throw new InvalidOperationException(); } "
                + "// C# 8 から found.Value switch { Some<int>(var value) => value, None _ => 0 }",
            LanguageVersion.CSharp73
        );

    private static Form UnionMatching =>
        new(
            "UnionMatching",
            "found switch { Some<int>(var value) => value, None => 0 }",
            LanguageVersion.CSharp15
        );

    private static SectionRef Rust(string anchor) => new(RustSources.Option, anchor);

    private static SectionRef[] FSharp(string name) =>
        [
            new(FSharpSources.OptionModule, $"Option.{name}"),
            new(FSharpSources.OptionModule, $"ValueOption.{name}"),
        ];

    private static SectionRef Options(string anchor) => new(FSharpSources.Options, anchor);

    private static SectionRef ValueOptions(string anchor) =>
        new(FSharpSources.ValueOptions, anchor);

    private static SectionRef CSharp(string anchor) => new(CSharpSources.Unions, anchor);

    private static SectionRef Try(string anchor) => new(RustSources.OperatorExpressions, anchor);

    private static Band[] Library(
        string formId,
        string example,
        params DiagnosticSpec[] enforcedBy
    ) =>
        Spans.Everywhere(
            new Provision.ByLibrary(new Form(formId, example, LanguageVersion.CSharp73))
            {
                EnforcedBy = enforcedBy,
            }
        );
}
