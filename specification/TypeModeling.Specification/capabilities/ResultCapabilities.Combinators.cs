namespace TypeModeling.Specification;

public static partial class ResultCapabilities
{
    /// <summary>成功の値の写像</summary>
    public static readonly Capability Map = new("Result.Map")
    {
        Group = Group.Result,
        Aspect = Aspect.Api,
        References = [Rust("method.map"), FSharp("map")],
        Semantics = "Map は成功の値だけを関数で写し、失敗はそのまま残す。",
        Bands = Library(
            "Map",
            "public static Result<TResult, TFailure> Map(this Result<TValue, TFailure> result, Func<TValue, TResult> selector); var doubled = parsed.Map(value => value * 2);"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>失敗の値の写像</summary>
    public static readonly Capability MapFailure = new("Result.MapFailure")
    {
        Group = Group.Result,
        Aspect = Aspect.Api,
        References = [Rust("method.map_err"), FSharp("mapError")],
        Semantics = "MapFailure は失敗の値だけを関数で写し、成功はそのまま残す。",
        Bands = Library(
            "MapFailure",
            "public static Result<TValue, TFailureMapped> MapFailure(this Result<TValue, TFailure> result, Func<TFailure, TFailureMapped> selector); "
                + "var described = parsed.MapFailure(failure => new OrderError(failure));"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>成功のときだけ次の Result へ進む連結</summary>
    public static readonly Capability Bind = new("Result.Bind")
    {
        Group = Group.Result,
        Aspect = Aspect.Api,
        References = [Rust("method.and_then"), Rust("method.and"), FSharp("bind"), Doc("remarks")],
        Semantics =
            "Bind は成功の値から次の Result を作り、失敗なら次を評価せずにその失敗を返す。And は成功なら与えた Result を返す。",
        Bands = Library(
            "Bind",
            "public static Result<TResult, TFailure> Bind(this Result<TValue, TFailure> result, Func<TValue, Result<TResult, TFailure>> binder); "
                + "public static Result<TResult, TFailure> And(this Result<TValue, TFailure> result, Result<TResult, TFailure> next); "
                + "var order = ParseId(text).Bind(FindOrder);"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>失敗のときだけ別の Result へ移る選択</summary>
    public static readonly Capability OrElse = new("Result.OrElse")
    {
        Group = Group.Result,
        Aspect = Aspect.Api,
        References = [Rust("method.or"), Rust("method.or_else")],
        Semantics =
            "OrElse は失敗の値から別の Result を作り、成功ならその成功を返す。Or は失敗なら与えた Result を返す。",
        Bands = Library(
            "OrElse",
            "public static Result<TValue, TFailureNext> OrElse(this Result<TValue, TFailure> result, Func<TFailure, Result<TValue, TFailureNext>> alternative); "
                + "public static Result<TValue, TFailureNext> Or(this Result<TValue, TFailure> result, Result<TValue, TFailureNext> alternative); "
                + "var config = ReadFile(path).OrElse(_ => ReadDefaults());"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>失敗のときに代わりの値を使う取り出し</summary>
    public static readonly Capability ValueOr = new("Result.ValueOr")
    {
        Group = Group.Result,
        Aspect = Aspect.Api,
        References =
        [
            Rust("method.unwrap_or"),
            Rust("method.unwrap_or_else"),
            FSharp("defaultValue"),
            FSharp("defaultWith"),
        ],
        Semantics =
            "ValueOr は成功なら成功の値を、失敗なら与えた値か、失敗の値から関数で作った値を返す。",
        Bands = Library(
            "ValueOr",
            "public TValue ValueOr(TValue fallback); public TValue ValueOr(Func<TFailure, TValue> fallback); "
                + "int port = parsed.ValueOr(8080); int length = parsed.ValueOr(failure => failure.Length);"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>case ごとの関数での一つの値への畳み込み</summary>
    public static readonly Capability Match = new("Result.Match")
    {
        Group = Group.Result,
        Aspect = Aspect.Api,
        References =
        [
            Rust("method.map_or"),
            Rust("method.map_or_else"),
            FSharp("fold"),
            FSharp("foldBack"),
        ],
        Semantics =
            "Match は成功の値と失敗の値のそれぞれに関数を当て、どちらか一方の結果を返す。fold は失敗のときに初期の状態を返す Match である。",
        Bands = Library(
            "Match",
            "public TResult Match<TResult>(Func<TValue, TResult> onSucceeded, Func<TFailure, TResult> onFailed); "
                + "public TResult Match<TResult>(Func<TValue, TResult> onSucceeded, TResult onFailed); "
                + "string message = parsed.Match(value => $\"{value}\", failure => failure); int total = parsed.Match(value => state + value, state);"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>値を変えない副作用の挟み込み</summary>
    public static readonly Capability Tap = new("Result.Tap")
    {
        Group = Group.Result,
        Aspect = Aspect.Api,
        References = [Rust("method.inspect"), Rust("method.inspect_err")],
        Semantics =
            "Tap は成功の値に、TapFailure は失敗の値に動作を当て、元の Result をそのまま返す。",
        Bands = Library(
            "Tap",
            "public static Result<TValue, TFailure> Tap(this Result<TValue, TFailure> result, Action<TValue> action); "
                + "public static Result<TValue, TFailure> TapFailure(this Result<TValue, TFailure> result, Action<TFailure> action); "
                + "return Parse(text).TapFailure(failure => logger.Warn(failure));"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>値についての問い</summary>
    public static readonly Capability Predicates = new("Result.Predicates")
    {
        Group = Group.Result,
        Aspect = Aspect.Api,
        References =
        [
            Rust("method.is_ok_and"),
            Rust("method.is_err_and"),
            FSharp("exists"),
            FSharp("forall"),
            FSharp("contains"),
        ],
        Semantics =
            "Exists は成功で値が条件を満たすか、ExistsFailure は失敗で値が条件を満たすか、ForAll は失敗か値が条件を満たすか、Contains は成功の値が与えた値と等しいかを返す。",
        Bands = Library(
            "Predicates",
            "public bool Exists(Func<TValue, bool> predicate); public bool ExistsFailure(Func<TFailure, bool> predicate); public bool ForAll(Func<TValue, bool> predicate); public bool Contains(TValue value); "
                + "bool positive = parsed.Exists(value => value > 0);"
        ),
        Verifications = [Verification.RuntimeLaws],
    };
}
