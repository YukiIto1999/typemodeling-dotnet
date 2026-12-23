namespace TypeModeling.Specification;

public static partial class OptionCapabilities
{
    /// <summary>値の写像</summary>
    public static readonly Capability Map = new("Option.Map")
    {
        Group = Group.Option,
        Aspect = Aspect.Api,
        References = [Rust("method.map"), .. FSharp("map"), Options("option-module")],
        Semantics = "Map は Some の値だけを関数で写し、None はそのまま残す。",
        Bands = Library(
            "Map",
            "public static Option<TResult> Map(this Option<T> option, Func<T, TResult> selector); var doubled = found.Map(value => value * 2);"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>Some のときだけ次の Option へ進む連結</summary>
    public static readonly Capability Bind = new("Option.Bind")
    {
        Group = Group.Option,
        Aspect = Aspect.Api,
        References = [Rust("method.and_then"), Rust("method.and"), .. FSharp("bind")],
        Semantics =
            "Bind は Some の値から次の Option を作り、None なら次を評価せずに None を返す。And は Some なら与えた Option を返す。",
        Bands = Library(
            "Bind",
            "public static Option<TResult> Bind(this Option<T> option, Func<T, Option<TResult>> binder); public static Option<TResult> And(this Option<T> option, Option<TResult> next); "
                + "var manager = FindEmployee(id).Bind(employee => employee.Manager);"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>None のときだけ別の Option へ移る選択</summary>
    public static readonly Capability OrElse = new("Option.OrElse")
    {
        Group = Group.Option,
        Aspect = Aspect.Api,
        References =
        [
            Rust("method.or"),
            Rust("method.or_else"),
            Rust("method.xor"),
            .. FSharp("orElse"),
            .. FSharp("orElseWith"),
        ],
        Semantics =
            "Or は None なら与えた Option を、OrElse は None なら関数で作った Option を返し、Some ならその Some を返す。Xor はちょうど一方が Some のときにその Some を返し、他は None を返す。",
        Bands = Library(
            "OrElse",
            "public static Option<T> Or(this Option<T> option, Option<T> alternative); public static Option<T> OrElse(this Option<T> option, Func<Option<T>> alternative); "
                + "public static Option<T> Xor(this Option<T> option, Option<T> other); var port = FromArguments().OrElse(FromEnvironment);"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>None のときに代わりの値を使う取り出し</summary>
    public static readonly Capability ValueOr = new("Option.ValueOr")
    {
        Group = Group.Option,
        Aspect = Aspect.Api,
        References =
        [
            Rust("method.unwrap_or"),
            Rust("method.unwrap_or_else"),
            .. FSharp("defaultValue"),
            .. FSharp("defaultWith"),
            Options("converting-options-with-default-values"),
            ValueOptions("value-option-functions"),
        ],
        Semantics = "ValueOr は Some なら値を、None なら与えた値か関数で作った値を返す。",
        Bands = Library(
            "ValueOr",
            "public T ValueOr(T fallback); public T ValueOr(Func<T> fallback); int port = found.ValueOr(8080); var name = found.ValueOr(() => Ask());"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>case ごとの関数での一つの値への畳み込み</summary>
    public static readonly Capability Match = new("Option.Match")
    {
        Group = Group.Option,
        Aspect = Aspect.Api,
        References =
        [
            Rust("method.map_or"),
            Rust("method.map_or_else"),
            .. FSharp("fold"),
            .. FSharp("foldBack"),
        ],
        Semantics =
            "Match は Some の値に関数を当てた結果か、None のときの値を返す。fold は None のときに初期の状態を返す Match である。",
        Bands = Library(
            "Match",
            "public TResult Match<TResult>(Func<T, TResult> onSome, Func<TResult> onNone); public TResult Match<TResult>(Func<T, TResult> onSome, TResult onNone); "
                + "string label = found.Match(value => $\"{value}\", () => \"なし\"); int total = found.Match(value => state + value, state);"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>値を変えない副作用の挟み込み</summary>
    public static readonly Capability Tap = new("Option.Tap")
    {
        Group = Group.Option,
        Aspect = Aspect.Api,
        References = [Rust("method.inspect")],
        Semantics = "Tap は Some の値に動作を当て、元の Option をそのまま返す。",
        Bands = Library(
            "Tap",
            "public static Option<T> Tap(this Option<T> option, Action<T> action); return Find(id).Tap(found => logger.Debug(found));"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>値についての問い</summary>
    public static readonly Capability Predicates = new("Option.Predicates")
    {
        Group = Group.Option,
        Aspect = Aspect.Api,
        References =
        [
            Rust("method.is_some_and"),
            Rust("method.is_none_or"),
            .. FSharp("exists"),
            .. FSharp("forall"),
            .. FSharp("contains"),
        ],
        Semantics =
            "Exists は Some で値が条件を満たすか、ForAll は None か値が条件を満たすか、Contains は Some の値が与えた値と等しいかを返す。",
        Bands = Library(
            "Predicates",
            "public bool Exists(Func<T, bool> predicate); public bool ForAll(Func<T, bool> predicate); public bool Contains(T value); bool adult = age.Exists(value => value >= 18);"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>条件を満たさない値の破棄</summary>
    public static readonly Capability Filter = new("Option.Filter")
    {
        Group = Group.Option,
        Aspect = Aspect.Api,
        References = [Rust("method.filter"), .. FSharp("filter")],
        Semantics = "Filter は Some の値が条件を満たせばその Some を、満たさなければ None を返す。",
        Bands = Library(
            "Filter",
            "public static Option<T> Filter(this Option<T> option, Func<T, bool> predicate); public static Option<T> Where(this Option<T> option, Func<T, bool> predicate); "
                + "var even = found.Filter(value => value % 2 == 0); var adult = from age in ParseAge(text) where age >= 18 select age;"
        ),
        Verifications = [Verification.RuntimeLaws],
    };
}
