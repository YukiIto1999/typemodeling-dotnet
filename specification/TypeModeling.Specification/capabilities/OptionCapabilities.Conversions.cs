namespace TypeModeling.Specification;

public static partial class OptionCapabilities
{
    /// <summary>値の 0 個か 1 個の列としての扱い</summary>
    public static readonly Capability ToEnumerable = new("Option.ToEnumerable")
    {
        Group = Group.Option,
        Aspect = Aspect.ConstructionAndConversion,
        References =
        [
            Rust("method.iter"),
            Rust("method.into_flat_iter"),
            Rust("impl-IntoIterator-for-Option%3CT%3E"),
            .. FSharp("count"),
            .. FSharp("iter"),
            .. FSharp("toArray"),
            .. FSharp("toList"),
            Options("converting-to-other-types"),
        ],
        Semantics = "Option は Some なら値だけを、None なら何も含まない列として扱える。",
        Bands = Library(
            "ToEnumerable",
            "public static IEnumerable<T> ToEnumerable(this Option<T> option); "
                + "foreach (var value in found.ToEnumerable()) { Use(value); } int count = found.ToEnumerable().Count(); var items = maybeItems.ToEnumerable().SelectMany(inner => inner);"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>Result への変換</summary>
    public static readonly Capability ToResult = new("Option.ToResult")
    {
        Group = Group.Option,
        Aspect = Aspect.ConstructionAndConversion,
        References = [Rust("method.ok_or"), Rust("method.ok_or_else")],
        Semantics = "ToResult は Some の値を成功に、None を与えた失敗か関数で作った失敗に写す。",
        Bands = Library(
            "ToResult",
            "public static Result<T, TFailure> ToResult(this Option<T> option, TFailure failure); public static Result<T, TFailure> ToResult(this Option<T> option, Func<TFailure> failure); "
                + "Result<User, string> user = FindUser(id).ToResult(\"見つからない\");"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>null を取りうる値との相互変換</summary>
    public static readonly Capability NullInterop = new("Option.NullInterop")
    {
        Group = Group.Option,
        Aspect = Aspect.Nullability,
        References =
        [
            .. FSharp("ofObj"),
            .. FSharp("toObj"),
            .. FSharp("ofNullable"),
            .. FSharp("toNullable"),
        ],
        Semantics =
            "null を取りうる値は null を None に、他の値を Some に写し、Option は None を null に、Some を値に写す。",
        Bands = Library(
            "NullableConversion",
            "public static Option<T> ToOption(this T? value) where T : class; public static Option<T> ToOption(this T? value) where T : struct; "
                + "public static T? ToNullable(this Option<T> option) where T : class; public static T? ToNullable(this Option<T> option) where T : struct; "
                + "参照型と値型の ToNullable は別の static class に置き、C# 7.3 の制約による候補の選別で呼び分ける。"
                + "Option<string> name = dictionary.GetValueOrDefault(key).ToOption(); int? port = found.ToNullable();"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>入れ子の Option の平坦化</summary>
    public static readonly Capability Flatten = new("Option.Flatten")
    {
        Group = Group.Option,
        Aspect = Aspect.Api,
        References = [Rust("method.flatten"), .. FSharp("flatten")],
        Semantics =
            "Flatten は Option の Option を、外側と内側がともに Some のときだけ Some の一段の Option にまとめる。",
        Bands = Library(
            "Flatten",
            "public static Option<T> Flatten(this Option<Option<T>> option); Option<int> flat = nested.Flatten();"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>Option と Result の入れ替え</summary>
    public static readonly Capability Transpose = new("Option.Transpose")
    {
        Group = Group.Option,
        Aspect = Aspect.Api,
        References = [Rust("method.transpose")],
        Semantics =
            "Transpose は Result を値に持つ Option を、Option を成功の値に持つ Result へ入れ替える。None は Succeeded(None) に、Some(Succeeded(x)) は Succeeded(Some(x)) に、Some(Failed(e)) は Failed(e) に写す。",
        Bands = Library(
            "Transpose",
            "public static Result<Option<T>, TFailure> Transpose(this Option<Result<T, TFailure>> option); Result<Option<int>, string> swapped = maybeParsed.Transpose();"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>持つ case と値の文字列表現</summary>
    public static readonly Capability Formatting = new("Option.Formatting")
    {
        Group = Group.Option,
        Aspect = Aspect.RuntimeBehavior,
        References = [Rust("impl-Debug-for-Option%3CT%3E")],
        Semantics = "Option の文字列表現は、持つ case の名前と値を示す。",
        Bands = Library(
            "CaseText",
            "Option.Some(1) を持つ Option<int> の ToString() は \"Some { Value = 1 }\"、None なら \"None\""
        ),
        Verifications = [Verification.RuntimeLaws],
    };
}
