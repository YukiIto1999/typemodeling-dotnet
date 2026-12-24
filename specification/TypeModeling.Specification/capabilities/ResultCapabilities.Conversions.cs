namespace TypeModeling.Specification;

public static partial class ResultCapabilities
{
    /// <summary>成功の値の 0 個か 1 個の列としての扱い</summary>
    public static readonly Capability ToEnumerable = new("Result.ToEnumerable")
    {
        Group = Group.Result,
        Aspect = Aspect.ConstructionAndConversion,
        References =
        [
            Rust("method.iter"),
            Rust("impl-IntoIterator-for-Result%3CT,+E%3E"),
            FSharp("count"),
            FSharp("iter"),
            FSharp("toArray"),
            FSharp("toList"),
        ],
        Semantics = "Result は成功なら成功の値だけを、失敗なら何も含まない列として扱える。",
        Bands = Library(
            "ToEnumerable",
            "public static IEnumerable<TValue> ToEnumerable(this Result<TValue, TFailure> result); "
                + "foreach (var value in parsed.ToEnumerable()) { Use(value); } int count = parsed.ToEnumerable().Count(); var array = parsed.ToEnumerable().ToArray();"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>Option への変換</summary>
    public static readonly Capability ToOption = new("Result.ToOption")
    {
        Group = Group.Result,
        Aspect = Aspect.ConstructionAndConversion,
        References =
        [
            Rust("method.ok"),
            Rust("method.err"),
            FSharp("toOption"),
            FSharp("toValueOption"),
        ],
        Semantics =
            "ToOption は成功の値を Some に、失敗を None に写す。ToFailureOption は失敗の値を Some に、成功を None に写す。",
        Bands = Library(
            "ToOption",
            "public static Option<TValue> ToOption(this Result<TValue, TFailure> result); public static Option<TFailure> ToFailureOption(this Result<TValue, TFailure> result); "
                + "Option<int> port = parsed.ToOption();"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>入れ子の Result の平坦化</summary>
    public static readonly Capability Flatten = new("Result.Flatten")
    {
        Group = Group.Result,
        Aspect = Aspect.Api,
        References = [Rust("method.flatten")],
        Semantics = "Flatten は成功の値が Result の Result を、内側の Result に一段まとめる。",
        Bands = Library(
            "Flatten",
            "public static Result<TValue, TFailure> Flatten(this Result<Result<TValue, TFailure>, TFailure> result); Result<int, string> flat = nested.Flatten();"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>Result と Option の入れ替え</summary>
    public static readonly Capability Transpose = new("Result.Transpose")
    {
        Group = Group.Result,
        Aspect = Aspect.Api,
        References = [Rust("method.transpose")],
        Semantics =
            "Transpose は Option を成功の値に持つ Result を、Result を値に持つ Option へ入れ替える。Succeeded(None) は None に、Succeeded(Some(x)) は Some(Succeeded(x)) に、Failed(e) は Some(Failed(e)) に写す。",
        Bands = Library(
            "Transpose",
            "public static Option<Result<TValue, TFailure>> Transpose(this Result<Option<TValue>, TFailure> result); Option<Result<int, string>> swapped = parsed.Transpose();"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>起きえない case を持つ Result からの取り出し</summary>
    public static readonly Capability Infallible = new("Result.Infallible")
    {
        Group = Group.Result,
        Aspect = Aspect.Api,
        References = [Rust("method.into_ok"), Rust("method.into_err")],
        Semantics =
            "失敗の型が Never の Result は必ず成功なので、IntoValue は例外を投げずに成功の値を返す。成功の型が Never なら IntoFailure は失敗の値を返す。",
        Bands = Library(
            "IntoValue",
            "public static TValue IntoValue(this Result<TValue, Never> result); public static TFailure IntoFailure(this Result<Never, TFailure> result); "
                + "Result<int, Never> always = Result.Succeeded(42); int value = always.IntoValue();",
            Diagnostics.NeverValueCreated
        ),
        Verifications = [Verification.RuntimeLaws, Verification.Corpus],
    };

    /// <summary>持つ case と値の文字列表現</summary>
    public static readonly Capability Formatting = new("Result.Formatting")
    {
        Group = Group.Result,
        Aspect = Aspect.RuntimeBehavior,
        References = [Rust("impl-Debug-for-Result%3CT,+E%3E")],
        Semantics = "Result の文字列表現は、持つ case の名前と値を示す。",
        Bands = Library(
            "CaseText",
            "Result.Succeeded(1) を持つ Result<int, string> の ToString() は \"Succeeded { Value = 1 }\"、Result.Failed(\"x\") なら \"Failed { Failure = x }\""
        ),
        Verifications = [Verification.RuntimeLaws],
    };
}
