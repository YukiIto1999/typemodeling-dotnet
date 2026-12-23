using static TypeModeling.Specification.ExclusionKind;

namespace TypeModeling.Specification;

/// <summary>F# の文書と FSharp.Core の module でどの能力にも写さない節</summary>
public static class FSharpDocumentExclusions
{
    /// <summary>関連の文書への参照の見出し</summary>
    public static readonly IReadOnlyList<Exclusion> SeeAlso =
    [
        .. new[]
        {
            FSharpSources.DiscriminatedUnions,
            FSharpSources.PatternMatching,
            FSharpSources.MatchExpressions,
            FSharpSources.ActivePatterns,
            FSharpSources.Options,
            FSharpSources.ValueOptions,
            FSharpSources.Results,
            FSharpSources.Records,
            FSharpSources.UnitsOfMeasure,
        }.SelectMany(source =>
            Excluding.Sections(
                source,
                NotNormative,
                "関連の文書への参照の一覧で、規範でない。",
                "see-also"
            )
        ),
    ];

    /// <summary>C# の pattern がそのまま与える F# の pattern</summary>
    public static readonly IReadOnlyList<Exclusion> Patterns =
    [
        .. Excluding.Sections(
            FSharpSources.PatternMatching,
            GivenByCSharp,
            "C# 11 の list pattern が配列を長さと位置ごとの pattern で照合する。C# 11 より前は無い。TypeModeling の型の list pattern は NonEmptyList.ListPattern が扱う。",
            "array-pattern"
        ),
        .. Excluding.Sections(
            FSharpSources.PatternMatching,
            GivenByCSharp,
            "C# 9 の括弧の pattern が結合を決める。C# 9 より前は無い。",
            "parenthesized-pattern"
        ),
        .. Excluding.Sections(
            FSharpSources.PatternMatching,
            GivenByCSharp,
            "C# 6 の nameof は定数の文字列で、C# 7.0 の定数 pattern に書ける(case nameof(OrderCreated):、name is nameof(OrderCreated))。",
            "nameof-pattern"
        ),
    ];

    /// <summary>確かめずに値を取り出す経路</summary>
    public static readonly IReadOnlyList<Exclusion> UncheckedValue =
    [
        .. Excluding.Sections(
            FSharpSources.OptionModule,
            Declined,
            "None で例外を投げて値を取り出す経路を作らない。代わりに Match、ValueOr、TryGetValue、switch で None の場合も書く。",
            "Option.get",
            "ValueOption.get"
        ),
        .. Excluding.Sections(
            FSharpSources.ValueOptions,
            Declined,
            "値が無いと InvalidOperationException を投げる Value を与えない。Option の Value は持つ case の値を返す。代わりに Match、ValueOr、TryGetValue、switch で書く。",
            "value-option-properties-and-methods"
        ),
    ];

    /// <summary>参照の option と値の option の間の変換</summary>
    public static readonly IReadOnlyList<Exclusion> RepresentationConversions =
    [
        .. Excluding.Sections(
            FSharpSources.OptionModule,
            Declined,
            "TypeModeling の Option は struct の一つだけで、参照と値の二つの表現を持たない。変換は要らず、Option<T> をそのまま使う。",
            "Option.ofValueOption",
            "Option.toValueOption",
            "ValueOption.ofOption",
            "ValueOption.toOption"
        ),
    ];
}
