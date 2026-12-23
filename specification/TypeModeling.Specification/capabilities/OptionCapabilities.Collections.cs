namespace TypeModeling.Specification;

public static partial class OptionCapabilities
{
    /// <summary>最初の None で止める列の束ね</summary>
    public static readonly Capability Sequence = new("Option.Sequence")
    {
        Group = Group.Option,
        Aspect = Aspect.Api,
        References =
        [
            Rust("impl-FromIterator%3COption%3CT%3E%3E-for-Option%3CV%3E"),
            Rust("impl-Sum%3COption%3CU%3E%3E-for-Option%3CT%3E"),
            Rust("impl-Product%3COption%3CU%3E%3E-for-Option%3CT%3E"),
        ],
        Semantics = "Sequence は Option の列を、全て Some なら値の列の Some に、そうでなければ None にまとめ、最初の None の後の要素を評価しない。Traverse は要素を関数で Option に写してから同じくまとめる。束ねた値の列は読み取り専用で、書き換えられる collection の型へ cast しても書き換えられない。和と積は束ねた後の Map で求める。",
        Bands = Library(
            "Sequence",
            "public static Option<IReadOnlyList<T>> Sequence(this IEnumerable<Option<T>> options); "
                + "public static Option<IReadOnlyList<TResult>> Traverse(this IEnumerable<TSource> source, Func<TSource, Option<TResult>> selector); "
                + "var total = fields.Traverse(TryParseAmount).Map(amounts => amounts.Sum());"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>二つ以上の Option の組み合わせ</summary>
    public static readonly Capability Zip = new("Option.Zip")
    {
        Group = Group.Option,
        Aspect = Aspect.Api,
        References =
        [
            Rust("method.zip"),
            Rust("method.zip_with"),
            Rust("method.unzip"),
            Rust("method.reduce"),
            .. FSharp("map2"),
            .. FSharp("map3"),
        ],
        Semantics = "Zip は全てが Some のときだけ値の組か、値を関数で組み合わせた値の Some を返す。Unzip は組の Option を Option の組に分ける。Reduce は両方が Some なら関数で組み合わせ、一方だけが Some ならその Some を返す。",
        Bands = Library(
            "Zip",
            "public static Option<(T, TOther)> Zip(this Option<T> option, Option<TOther> other); "
                + "public static Option<TResult> Zip(this Option<T> option, Option<TOther> other, Func<T, TOther, TResult> combine); "
                + "Zip は三つから八つの Option を取る多引数の版も持つ。public static (Option<T>, Option<TOther>) Unzip(this Option<(T, TOther)> option); "
                + "public static Option<T> Reduce(this Option<T> option, Option<T> other, Func<T, T, T> combine); var area = width.Zip(height, (w, h) => w * h);"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>None を呼び出し元へそのまま返す早期の return</summary>
    public static readonly Capability EarlyReturn = new("Option.EarlyReturn")
    {
        Group = Group.Option,
        Aspect = Aspect.Api,
        References =
        [
            Rust("impl-Try-for-Option%3CT%3E"),
            Rust("impl-FromResidual%3COption%3C!%3E%3E-for-Option%3CT%3E"),
            Rust("impl-FromResidual%3CYeet%3C()%3E%3E-for-Option%3CT%3E"),
            Rust("impl-Residual%3CT%3E-for-Option%3C!%3E"),
            Try("r-expr.try"),
            Try("r-expr.try.syntax"),
            Try("r-expr.try.intro"),
            Try("r-expr.try.restricted-types"),
        ],
        Semantics = "Option の式が None なら、囲む関数の Option として直ちに None を返し、Some なら値を式の値として続ける。",
        Bands = Spans.Everywhere(
            new Provision.ByAlternative(
                new Form(
                    "IsNoneOrQuery",
                    "public bool IsNone([MaybeNullWhen(true)] out T value); if (FindUser(id).IsNone(out var user)) { return Option.None; } "
                        + "public static Option<TResult> Select(this Option<T> option, Func<T, TResult> selector); "
                        + "public static Option<TResult> SelectMany(this Option<T> option, Func<T, Option<TIntermediate>> binder, Func<T, TIntermediate, TResult> project); "
                        + "var city = from user in FindUser(id) from address in user.Address select address.City;",
                    LanguageVersion.CSharp73
                ),
                "式の途中から関数を抜けられないので、None の確かめを if 文と return に分けて書くか、続きを query 式の from に連ねる。",
                "C# に式の中から囲む関数を抜ける演算子が無く、利用者の型に演算子の意味を与える仕組みも無い。"
            )
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>非同期の Option の組み合わせ子</summary>
    public static readonly Capability Async = new("Option.Async")
    {
        Group = Group.Option,
        Aspect = Aspect.Api,
        LibraryRationale =
            "Rust と F# は非同期の中でも ? と computation expression で Option を連ねられる。C# の await と Option を組み合わせる操作は言語にも BCL にも無いので、Result と同じ名前の Task と ValueTask の組み合わせ子を TypeModeling が独自に持つ。",
        Semantics = "非同期の組み合わせ子は、同期の組み合わせ子と同じ意味を、Option を返す Task と ValueTask と、Task と ValueTask を返す関数に与える。",
        Bands = Library(
            "AsyncCombinators",
            "public static Task<Option<TResult>> MapAsync(this Task<Option<T>> option, Func<T, TResult> selector); "
                + "public static Task<Option<TResult>> MapAsync(this Option<T> option, Func<T, Task<TResult>> selector); "
                + "public static Task<Option<TResult>> BindAsync(this Task<Option<T>> option, Func<T, Task<Option<TResult>>> binder); "
                + "OrElseAsync、FilterAsync、TapAsync、MatchAsync、ValueOrAsync、TraverseAsync と、query 式のための Task<Option> の Select と SelectMany も、Task と ValueTask の全ての組み合わせで同じ名前を持つ。netstandard2.0 は System.Threading.Tasks.Extensions の ValueTask を使う。"
                + "var user = await FindUserAsync(id).BindAsync(LoadProfileAsync);"
        ),
        Verifications = [Verification.RuntimeLaws],
    };
}
