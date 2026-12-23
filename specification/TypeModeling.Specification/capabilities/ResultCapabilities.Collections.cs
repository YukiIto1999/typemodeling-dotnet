namespace TypeModeling.Specification;

public static partial class ResultCapabilities
{
    /// <summary>最初の失敗で止める列の束ね</summary>
    public static readonly Capability Sequence = new("Result.Sequence")
    {
        Group = Group.Result,
        Aspect = Aspect.Api,
        References =
        [
            Rust("impl-FromIterator%3CResult%3CT,+E%3E%3E-for-Result%3CV,+E%3E"),
            Rust("impl-Sum%3CResult%3CU,+E%3E%3E-for-Result%3CT,+E%3E"),
            Rust("impl-Product%3CResult%3CU,+E%3E%3E-for-Result%3CT,+E%3E"),
        ],
        Semantics = "Sequence は Result の列を、全て成功なら成功の値の列の成功に、そうでなければ最初の失敗にまとめ、最初の失敗の後の要素を評価しない。Traverse は要素を関数で Result に写してから同じくまとめる。束ねた値の列は読み取り専用で、書き換えられる collection の型へ cast しても書き換えられない。和と積は束ねた後の Map で求める。",
        Bands = Library(
            "Sequence",
            "public static Result<IReadOnlyList<TValue>, TFailure> Sequence(this IEnumerable<Result<TValue, TFailure>> results); "
                + "public static Result<IReadOnlyList<TResult>, TFailure> Traverse(this IEnumerable<TSource> source, Func<TSource, Result<TResult, TFailure>> selector); "
                + "var total = lines.Traverse(ParseAmount).Map(amounts => amounts.Sum());"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>全ての失敗を集める束ね</summary>
    public static readonly Capability Accumulate = new("Result.Accumulate")
    {
        Group = Group.Result,
        Aspect = Aspect.Api,
        LibraryRationale =
            "Rust と F# の標準は最初の失敗で止める束ねだけを持つ。入力の検証では全ての失敗を一度に返したいので、F# の Validation に当たる集める束ねを TypeModeling が独自に持つ。",
        Semantics = "Accumulate と Zip は全ての Result を評価し、全て成功なら値を組み合わせた成功を、一つでも失敗なら起きた全ての失敗を順に並べた空でない列の失敗を返す。Accumulate が束ねた成功の値の列は読み取り専用で、書き換えられる collection の型へ cast しても書き換えられない。",
        Bands = Library(
            "Accumulate",
            "public static Result<IReadOnlyList<TValue>, NonEmptyList<TFailure>> Accumulate(this IEnumerable<Result<TValue, TFailure>> results); "
                + "public static Result<IReadOnlyList<TResult>, NonEmptyList<TFailure>> Accumulate(this IEnumerable<TSource> source, Func<TSource, Result<TResult, TFailure>> selector); "
                + "public static Result<TResult, NonEmptyList<TFailure>> Zip(this Result<TFirst, TFailure> first, Result<TSecond, TFailure> second, Func<TFirst, TSecond, TResult> combine); "
                + "Zip は三つから八つの Result を取る多引数の版も持つ。var customer = name.Zip(email, age, (n, e, a) => new Customer(n, e, a));"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>失敗を呼び出し元へそのまま返す早期の return</summary>
    public static readonly Capability EarlyReturn = new("Result.EarlyReturn")
    {
        Group = Group.Result,
        Aspect = Aspect.Api,
        References =
        [
            Rust("impl-Try-for-Result%3CT,+E%3E"),
            Rust("impl-FromResidual%3CResult%3C!,+E%3E%3E-for-Result%3CT,+F%3E"),
            Rust("impl-FromResidual%3CYeet%3CE%3E%3E-for-Result%3CT,+F%3E"),
            Rust("impl-Residual%3CT%3E-for-Result%3C!,+E%3E"),
            Try("r-expr.try"),
            Try("r-expr.try.syntax"),
            Try("r-expr.try.intro"),
            Try("r-expr.try.restricted-types"),
        ],
        Semantics = "Result の式が失敗なら、その失敗を囲む関数の Result として直ちに返し、成功なら成功の値を式の値として続ける。",
        Bands = Spans.Everywhere(
            new Provision.ByAlternative(
                new Form(
                    "IsFailedOrQuery",
                    "public bool IsFailed(out Failed<TFailure> failed, [MaybeNullWhen(true)] out TValue value); "
                        + "if (ParseId(text).IsFailed(out var failed, out var id)) { return failed; } "
                        + "public static Result<TResult, TFailure> Select(this Result<TValue, TFailure> result, Func<TValue, TResult> selector); "
                        + "public static Result<TResult, TFailure> SelectMany(this Result<TValue, TFailure> result, Func<TValue, Result<TIntermediate, TFailure>> binder, Func<TValue, TIntermediate, TResult> project); "
                        + "var order = from id in ParseId(text) from found in FindOrder(id) select found;",
                    LanguageVersion.CSharp73
                ),
                "式の途中から関数を抜けられないので、失敗の確かめを if 文と return に分けて書くか、続きを query 式の from に連ねる。? と違い、失敗の型を From で暗黙に変換しないので、型が違う失敗は先に MapFailure で写す。",
                "C# に式の中から囲む関数を抜ける演算子が無く、利用者の型に演算子の意味を与える仕組みも無い。"
            )
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>非同期の Result の組み合わせ子</summary>
    public static readonly Capability Async = new("Result.Async")
    {
        Group = Group.Result,
        Aspect = Aspect.Api,
        LibraryRationale =
            "Rust と F# は非同期の中でも ? と computation expression で Result を連ねられる。C# の await と Result を組み合わせる操作は言語にも BCL にも無いので、TypeModeling が Task と ValueTask の組み合わせ子を独自に持つ。",
        Semantics = "非同期の組み合わせ子は、同期の組み合わせ子と同じ意味を、Result を返す Task と ValueTask と、Task と ValueTask を返す関数に与える。",
        Bands = Library(
            "AsyncCombinators",
            "public static Task<Result<TResult, TFailure>> MapAsync(this Task<Result<TValue, TFailure>> result, Func<TValue, TResult> selector); "
                + "public static Task<Result<TResult, TFailure>> MapAsync(this Result<TValue, TFailure> result, Func<TValue, Task<TResult>> selector); "
                + "public static Task<Result<TResult, TFailure>> BindAsync(this Task<Result<TValue, TFailure>> result, Func<TValue, Task<Result<TResult, TFailure>>> binder); "
                + "MapFailureAsync、OrElseAsync、TapAsync、MatchAsync、ValueOrAsync、TraverseAsync と、query 式のための Task<Result> の Select と SelectMany も、Task と ValueTask の全ての組み合わせで同じ名前を持つ。netstandard2.0 は System.Threading.Tasks.Extensions の ValueTask を使う。"
                + "var saved = await ParseAsync(text).BindAsync(SaveAsync);"
        ),
        Verifications = [Verification.RuntimeLaws],
    };
}
