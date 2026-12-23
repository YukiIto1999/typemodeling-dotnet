using static TypeModeling.Specification.LanguageVersion;

namespace TypeModeling.Specification;

/// <summary>union の型の member と union を認識する型の能力</summary>
public static partial class UnionCapabilities
{
    /// <summary>利用者が member を書く union の型</summary>
    public static readonly Capability CustomUnion = new("Union.CustomUnion")
    {
        Group = Group.Union,
        Aspect = Aspect.Declaration,
        References =
        [
            Unions("union-types"),
            Unions("union-members"),
            Unions("union-creation-members"),
            Unions("value-property"),
            Unions("well-formedness"),
            Unions("examples-of-union-types"),
            Unions("classes-as-union-types"),
            Unions("resolved-deriving-from-a-union-class"),
            Unions("resolved-what-to-do-about-bad-apis"),
            Unions("resolved-ref-ness-of-constructors-parameter"),
            Unions("should-compiler-report-an-error-for-custom-union-declarations-in-source-that-are-missing-the-minimal-set-of-apis"),
        ],
        Semantics =
            "UnionAttribute を持つ class か struct は union の型で、引数一つ(値か in)の公開の作成の member が case 型を定め、object? か object の Value を持つ。Value は null か case 型の値だけを返し、作成の member と非 boxing の access は Value と矛盾しない。",
        Bands =
        [
            Spans.Between(CSharp73, CSharp14, Library(CustomForm, Diagnostics.UnionWithoutCreationMember, Diagnostics.UnionWithoutValue)),
            Spans.Between(CSharp15, CSharp15, new Provision.ByLanguage(CustomForm)),
        ],
        RetiredForms =
        [
            new(
                new(
                    new(
                        "PartialConstructorWithConstructorAttribute",
                        "[Union] public partial struct Pet { [JsonConstructor] public partial Pet(Cat value); partial void Case(Dog value); }",
                        CSharp14
                    ),
                    CustomForm,
                    CodeFixes.MigrateUnionPartialConstructorForm
                ),
                Diagnostics.UnionPartialConstructorFormRetired,
                "0.6.0"
            ),
        ],
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    /// <summary>union の member provider</summary>
    public static readonly Capability MemberProvider = new("Union.MemberProvider")
    {
        Group = Group.Union,
        Aspect = Aspect.Declaration,
        References = [Unions("union-member-providers"), Unions("union-creation-members")],
        Semantics =
            "union の型が直接含み実装する公開の interface IUnionMembers は member provider で、union の member はその上だけで探し、作成の member は union の型を返す引数一つの static の Create である。" +
            "C# 8〜14 は provider への cast の Value を照合し、C# 15 は union の値をそのまま照合する。",
        Bands =
        [
            .. Spans.LanguageLacks(CSharp73, CSharp8, ProviderForm, "C# 7.3 は interface に static の member を書けない。代わりに union の型そのものにコンストラクタと Value を置く。"),
            new(CSharp8, CSharp14, Library(ProviderForm, Diagnostics.UnionWithoutCreationMember, Diagnostics.UnionWithoutValue))
            {
                Runtimes = [Runtime.Net10, Runtime.Net11],
            },
            Spans.Between(CSharp15, CSharp15, new Provision.ByLanguage(ProviderMatchingForm)),
            .. ProviderWithoutDefaultImplementation(),
        ],
        Migrations = [new(ProviderForm, ProviderMatchingForm, CodeFixes.MigrateUnionMatching)],
        Verifications = [Verification.Corpus],
    };

    /// <summary>非 boxing の access(HasValue・TryGetValue の明示の呼び出しと C# 15 の直接の照合)</summary>
    public static readonly Capability NonBoxingAccess = new("Union.NonBoxingAccess")
    {
        Group = Group.Union,
        Aspect = Aspect.Api,
        References =
        [
            Unions("non-boxing-access-members"),
            Unions("the-non-boxing-union-access-pattern"),
            Unions("resolved-trygetvalue-matching-conversions"),
            Unions("resolved-nullable-value-types-as-case-types-and-their-interaction-with-trygetvalue"),
            Unions("trygetvalue-and-nullable-analysis"),
        ],
        Semantics =
            "HasValue は Value が null でないときだけ真、TryGetValue は Value がその case 型の null でない値のときだけ真でその値を渡し、照合はこれらを Value の照合と同じ意味で使う。" +
            "値型の case を持つ [Union] の union 宣言の形には、generator が case 別の保持と HasValue、Nullable を外した case 型ごとの TryGetValue を生成し、値型の case を boxing せずに読める。" +
            "値型の case を持つ union では生成の形が C# 15 の custom union として最終形で、参照型の case だけの union は C# 15 の union 宣言の lowering と同じ object の Value だけを持つ。" +
            "C# 14 までは言語が union の値への型の pattern を HasValue と TryGetValue に下ろさないので、利用者が HasValue と TryGetValue を明示して呼ぶ。" +
            "C# 15 では union の値への直接の型の pattern(reading is int number)を言語が HasValue と TryGetValue に下ろし、値型の case を boxing せずに照合する。" +
            "明示の呼び出しは C# 15 でも同じ意味で boxing しないので書き換えない。",
        Bands =
        [
            Spans.Between(CSharp73, CSharp14, Library(TryGetValueForm, Diagnostics.ResultValueCast)),
            Spans.Between(CSharp15, CSharp15, new Provision.ByLanguage(DirectMatchForm)),
        ],
        Migrations =
        [
            new(TryGetValueForm, DirectMatchForm, CodeFixes.MigrateUnionMatching)
            {
                Exclusions =
                [
                    new(
                        "ExplicitNonBoxingCall",
                        "HasValue と TryGetValue の明示の呼び出しは、C# 15 の直接の型の pattern が下ろす呼び出しと同じで、後の形でも同じ意味で boxing しない。照合の書き方を選ぶのは利用者なので、code fix は書き換えない。"
                    ),
                    new(
                        "RejectedValueCast",
                        "Value の case 型への cast は前の形で error(TYPMOD016)になり、後の形でも同じ error になるので、移行で保つ意味が無い。cast は照合でないので、code fix は書き換えない。"
                    ),
                ],
            },
        ],
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    /// <summary>union を認識する属性と interface の型</summary>
    public static readonly Capability Polyfill = new("Union.Polyfill")
    {
        Group = Group.Union,
        Aspect = Aspect.RuntimeBehavior,
        References =
        [
            Unions("union-interfaces"),
            Unions("union-access-interface"),
            Unions("namespace-of-iunion-interface"),
            Unions("resolved-what-if-types-for-union-declaration-are-missing"),
            Unions("resolved-design-of-generic-iunion-interface"),
        ],
        Semantics =
            "union の型は System.Runtime.CompilerServices の UnionAttribute を持って IUnion を実装し、コンパイラは名前でこれらを認識し、実行時は IUnion.Value で中身を読める。",
        Bands =
        [
            new(CSharp73, CSharp15, Library(PolyfillForm)) { Runtimes = [Runtime.NetStandard20, Runtime.Net10] },
            new(CSharp73, CSharp15, new Provision.ByLanguage(PolyfillForm)) { Runtimes = [Runtime.Net11] },
        ],
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    /// <summary>既定の実装の無い実行時(netstandard2.0)の C# 8〜14 で member provider を書けない版ごとの帯</summary>
    /// <returns>版ごとの帯</returns>
    /// <remarks>Roslyn 4.14 と 5.0 の CS8701 と 5.12 のその版で使えない機能の error による LangVersion 15 の要求</remarks>
    private static IEnumerable<Band> ProviderWithoutDefaultImplementation() =>
        SupportRange
            .LanguageVersions.Where(version => CSharp8 <= version && version <= CSharp14)
            .Select(version => new Band(
                version,
                version,
                new Provision.Impossible(
                    "既定の実装の無い実行時(netstandard2.0)では、C# 14 までは interface に static の Create を書けない。代わりに union の型そのものにコンストラクタと Value を置く。C# 15 は既定の実装の無い実行時でも interface の static の member を許す。",
                    new Detection.RejectedByCompiler(ProviderForm, ["CS8701", Spans.FeatureUnavailable(version)])
                )
            )
            {
                Runtimes = [Runtime.NetStandard20],
            });

    private static Form CustomForm =>
        new(
            "CustomUnion",
            "[Union] public readonly struct Shape : IUnion { public Shape(Circle value) { … } public Shape(Square value) { … } public object? Value { get; } }",
            CSharp73
        );

    private static Form ProviderForm =>
        new(
            "MemberProvider",
            "[Union] public sealed class Outcome<T> : Outcome<T>.IUnionMembers { public interface IUnionMembers { static Outcome<T> Create(T value) => …; object? Value { get; } } … } "
                + "((Outcome<int>.IUnionMembers)outcome).Value is int number",
            CSharp8
        );

    private static Form ProviderMatchingForm => new("ProviderMatching", "outcome is int number(member provider を持つ union の値への照合)", CSharp15);

    private static Form TryGetValueForm =>
        new(
            "TryGetValue",
            "if (shape.TryGetValue(out Circle circle)) { … }(HasValue と TryGetValue を持つ union の型。値型の case を持つ [Union] の union 宣言の形には generator が生成する)",
            CSharp73
        );

    private static Form DirectMatchForm =>
        new(
            "DirectMatch",
            "if (reading is int number) { … }(HasValue と TryGetValue を持つ union の値への直接の型の pattern。言語が HasValue と TryGetValue に下ろす)",
            CSharp15
        );

    private static Form PolyfillForm =>
        new(
            "RecognizedByName",
            "[Union] か union の宣言だけを書き、UnionAttribute と IUnion を書かない(netstandard2.0 と net10.0 は assembly ごとに internal と Embedded の型を生成し、net11.0 は BCL の型を使う)",
            CSharp73
        );
}
