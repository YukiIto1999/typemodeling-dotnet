using static TypeModeling.Specification.ExclusionKind;

namespace TypeModeling.Specification;

/// <summary>Rust の core の Option と Result でどの能力にも写さない節</summary>
public static class RustOptionAndResultExclusions
{
    private const string Borrowing =
        "参照と借用の Option と Result を作る変換と走査。C# の struct の Option と Result は代入で写し、中の参照型の値は参照を共有するので、C# の規則に従う。";

    private const string Cloning =
        "複製と Copy の trait。C# の struct は代入で写し、参照型は参照を共有するので、C# の規則に従う。";

    /// <summary>所有・借用・複製</summary>
    public static readonly IReadOnlyList<Exclusion> Ownership =
    [
        .. Excluding.Sections(
            RustSources.Option,
            NotTypeModeling,
            Borrowing,
            "method.as_ref",
            "method.as_mut",
            "method.as_pin_ref",
            "method.as_pin_mut",
            "method.as_slice",
            "method.as_mut_slice",
            "method.as_deref",
            "method.as_deref_mut",
            "method.iter_mut",
            "method.copied",
            "method.cloned",
            "method.copied-1",
            "method.cloned-1",
            "method.flatten_ref",
            "method.flatten_ref-1",
            "method.flatten_mut",
            "impl-From%3C%26Option%3CT%3E%3E-for-Option%3C%26T%3E",
            "impl-From%3C%26mut+Option%3CT%3E%3E-for-Option%3C%26mut+T%3E",
            "impl-IntoIterator-for-%26Option%3CT%3E",
            "impl-IntoIterator-for-%26mut+Option%3CT%3E"
        ),
        .. Excluding.Sections(
            RustSources.Result,
            NotTypeModeling,
            Borrowing,
            "method.as_ref",
            "method.as_mut",
            "method.as_deref",
            "method.as_deref_mut",
            "method.iter_mut",
            "method.copied",
            "method.cloned",
            "method.copied-1",
            "method.cloned-1",
            "impl-IntoIterator-for-%26Result%3CT,+E%3E",
            "impl-IntoIterator-for-%26mut+Result%3CT,+E%3E"
        ),
        .. Excluding.Sections(
            RustSources.Option,
            NotTypeModeling,
            Cloning,
            "impl-Clone-for-Option%3CT%3E",
            "impl-CloneFromCell-for-Option%3CT%3E",
            "impl-Copy-for-Option%3CT%3E",
            "impl-UseCloned-for-Option%3CT%3E"
        ),
        .. Excluding.Sections(
            RustSources.Result,
            NotTypeModeling,
            Cloning,
            "impl-Clone-for-Result%3CT,+E%3E",
            "impl-CloneFromCell-for-Result%3CT,+E%3E",
            "impl-Copy-for-Result%3CT,+E%3E",
            "impl-UseCloned-for-Result%3CT,+E%3E"
        ),
    ];

    /// <summary>確かめずに値を取り出す経路</summary>
    public static readonly IReadOnlyList<Exclusion> UncheckedValue =
    [
        .. Excluding.Sections(
            RustSources.Option,
            Declined,
            "None で panic するか未定義の動作になる、確かめずに値を取り出す経路を作らない。TYPMOD016 が Value の case 型への cast による取り出しも禁じる。代わりに Match、ValueOr、TryGetValue、switch で None の場合も書く。",
            "method.expect",
            "method.unwrap",
            "method.unwrap_unchecked"
        ),
        .. Excluding.Sections(
            RustSources.Result,
            Declined,
            "反対の case で panic するか未定義の動作になる、確かめずに成功か失敗の値を取り出す経路を作らない。TYPMOD016 が Value の case 型への cast による取り出しも禁じる。代わりに Match、ValueOr、TryGetValue、switch で両方の case を書く。",
            "method.expect",
            "method.unwrap",
            "method.unwrap_unchecked",
            "method.expect_err",
            "method.unwrap_err",
            "method.unwrap_err_unchecked"
        ),
    ];

    /// <summary>型の既定値による取り出し</summary>
    public static readonly IReadOnlyList<Exclusion> DefaultValue =
    [
        .. new[] { RustSources.Option, RustSources.Result }.SelectMany(source =>
            Excluding.Sections(
                source,
                Declined,
                "C# の default(T) は参照型で null になり、Default trait に当たる型の既定値の概念が無いので、既定値で取り出す経路を作らない。代わりに ValueOr(値) か Map(…).ValueOr(値) で値を明示する。",
                "method.unwrap_or_default",
                "method.map_or_default"
            )
        ),
    ];

    /// <summary>その場で値を入れる・取り出す・置き換える操作</summary>
    public static readonly IReadOnlyList<Exclusion> Mutation =
    [
        .. Excluding.Sections(
            RustSources.Option,
            Declined,
            "Option は不変の値で、その場で値を入れ、取り出し、置き換える method を持たない。代わりに新しい Option を作って変数に代入する。",
            "method.insert",
            "method.get_or_insert",
            "method.get_or_insert_with",
            "method.get_or_try_insert_with",
            "method.take",
            "method.take_if",
            "method.replace"
        ),
        .. Excluding.Sections(
            RustSources.Option,
            Declined,
            "Option は不変の値で、C# に Default trait に当たる型の既定値の概念も無いので、既定値をその場で入れる method を持たない。代わりに found = Option.Some(found.ValueOr(値)); と新しい値を変数に代入する。",
            "method.get_or_insert_default"
        ),
    ];

    /// <summary>Poll への ? の伝播</summary>
    public static readonly IReadOnlyList<Exclusion> Poll =
    [
        .. Excluding.Sections(
            RustSources.Result,
            NotTypeModeling,
            "Poll と Try trait による非同期の poll への ? の伝播。C# の async は Task と ValueTask の await に従い、await で得た Result を同期の組み合わせ子で扱う。",
            "impl-FromResidual%3CResult%3C!,+E%3E%3E-for-Poll%3CResult%3CT,+F%3E%3E",
            "impl-FromResidual%3CResult%3C!,+E%3E%3E-for-Poll%3COption%3CResult%3CT,+F%3E%3E%3E"
        ),
    ];
}
