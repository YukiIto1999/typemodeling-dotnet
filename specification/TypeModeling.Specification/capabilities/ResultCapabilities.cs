namespace TypeModeling.Specification;

/// <summary>Result と組み合わせ子の能力</summary>
/// <remarks>
/// Result: case 型 Succeeded と Failed を持つ struct の union で C# 15 の利用者に言語の union として見える型
/// 組み合わせ子: 全ての言語の版と実行時で同じ名前と署名
/// Option の群と揃えた名前の約束
/// </remarks>
public static partial class ResultCapabilities
{
    /// <summary>成功か想定内の失敗のどちらか一方を持つ型</summary>
    public static readonly Capability Type = new("Result.Type")
    {
        Group = Group.Result,
        Aspect = Aspect.Declaration,
        References =
        [
            Rust("variant.Ok"),
            Rust("variant.Err"),
            Doc("results"),
            Doc("syntax"),
            CSharp("union-types"),
        ],
        Semantics =
            "Result<TValue, TFailure> は成功の値を持つ Succeeded<TValue> か、想定内の失敗を持つ Failed<TFailure> のどちらか一方の値である。",
        Bands = Library(
            "ResultType",
            "public readonly struct Result<TValue, TFailure> : IUnion, IEquatable<Result<TValue, TFailure>>, IComparable<Result<TValue, TFailure>>; "
                + "public readonly record struct Succeeded<TValue>(TValue Value); public readonly record struct Failed<TFailure>(TFailure Failure);"
        ),
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    /// <summary>case の値からの構築</summary>
    public static readonly Capability Construction = new("Result.Construction")
    {
        Group = Group.Result,
        Aspect = Aspect.ConstructionAndConversion,
        References = [CSharp("union-creation-members"), CSharp("union-conversions")],
        Semantics =
            "case の値は Result へ暗黙に変換でき、失敗の型か成功の型を書かずに Result を作れる。"
            + "C# は片方の case の値から反対側の型を推論できないので、両方の case を返す lambda には戻り値の型を書く。",
        Bands = Library(
            "CaseConversion",
            "public static Succeeded<TValue> Succeeded<TValue>(TValue value); public static Failed<TFailure> Failed<TFailure>(TFailure failure); "
                + "Result<int, string> parsed = Result.Succeeded(42); Result<int, string> rejected = Result.Failed(\"数以外の入力\");"
        ),
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    /// <summary>case の照合</summary>
    public static readonly Capability Matching = new("Result.Matching")
    {
        Group = Group.Result,
        Aspect = Aspect.Matching,
        References =
        [
            Rust("method.is_ok"),
            Rust("method.is_err"),
            FSharp("isOk"),
            FSharp("isError"),
            Doc("remarks"),
            CSharp("union-matching"),
        ],
        Semantics =
            "Result の照合は持つ case の値に pattern を当て、Succeeded と Failed の二つの arm で網羅になる。"
            + "C# 15 の照合が case の値に pattern を当てるのは静的な型が Result の式だけで、object に入れた Result への Succeeded<TValue> と Failed<TFailure> の型 pattern は持つ case によらず一致しない。",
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
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    /// <summary>boxing しない case の取り出し</summary>
    public static readonly Capability CaseAccess = new("Result.CaseAccess")
    {
        Group = Group.Result,
        Aspect = Aspect.RuntimeBehavior,
        References =
        [
            CSharp("value-property"),
            CSharp("non-boxing-access-members"),
            CSharp("the-non-boxing-union-access-pattern"),
            CSharp("trygetvalue-and-nullable-analysis"),
        ],
        Semantics =
            "case の値は、持つ case を確かめる問い合わせでだけ取り出せ、確かめずに取り出す経路は無い。",
        Bands = Library(
            "TryGetValue",
            "public bool HasValue { get; } public bool TryGetValue(out Succeeded<TValue> value); public bool TryGetValue(out Failed<TFailure> value); "
                + "if (parsed.TryGetValue(out Succeeded<int> succeeded)) { Use(succeeded.Value); } // (Succeeded<int>)parsed.Value は TYPMOD016",
            Diagnostics.ResultValueCast
        ),
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    /// <summary>case を持たない値の禁止</summary>
    public static readonly Capability DefaultState = new("Result.DefaultState")
    {
        Group = Group.Result,
        Aspect = Aspect.DeclarationConstraint,
        References =
        [
            new(RustSources.Enumerations, "r-items.enum.intro"),
            CSharp("well-formedness"),
            CSharp("obsolete-clarify-rules-around-default-values-of-struct-union-types"),
        ],
        Semantics =
            "Result の値は Succeeded か Failed のどちらかを持つ。どちらも持たない default の値は、作る式を診断で拒み、拒めずに作られた値の観測は欠陥として送出する。"
            + "どちらも持たない値への問い合わせで送出しないのは HasValue だけで、C# 15 の null pattern(r is null と null の arm)は HasValue を読んでその値に一致する。"
            + "case の pattern と、case の arm を持つ switch は、_ の arm の有無によらず InvalidOperationException を投げる。",
        Bands = Spans.Everywhere(
            new Provision.ByAlternative(
                new Form(
                    "InitializedResult",
                    "Result<int, string> parsed = Result.Succeeded(0); // default(Result<int, string>) と new Result<int, string>() は TYPMOD015",
                    LanguageVersion.CSharp73
                ),
                "default 式と引数なしの構築は 015 が禁じるが、配列の要素と初期化子の無い field の default は検出できず、HasValue 以外の観測が InvalidOperationException を投げる",
                "C# の struct は全ての型に case を持たない default の値があり、言語はそれを禁じられない"
            )
            {
                EnforcedBy = [Diagnostics.UninitializedUnion],
            }
        ),
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    private static Form ValueMatching =>
        new(
            "ValueMatching",
            "switch (parsed.Value) { case Succeeded<int> succeeded: return succeeded.Value; case Failed<string> failed: return Report(failed.Failure); default: throw new InvalidOperationException(); } "
                + "// C# 8 から parsed.Value switch { Succeeded<int>(var value) => value, Failed<string>(var failure) => Report(failure) }",
            LanguageVersion.CSharp73
        );

    private static Form UnionMatching =>
        new(
            "UnionMatching",
            "parsed switch { Succeeded<int>(var value) => value, Failed<string>(var failure) => Report(failure) }",
            LanguageVersion.CSharp15
        );

    private static SectionRef Rust(string anchor) => new(RustSources.Result, anchor);

    private static SectionRef FSharp(string name) =>
        new(FSharpSources.ResultModule, $"Result.{name}");

    private static SectionRef Doc(string anchor) => new(FSharpSources.Results, anchor);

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
