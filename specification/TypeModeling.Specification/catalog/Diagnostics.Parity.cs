namespace TypeModeling.Specification;

/// <summary>TypeModeling の診断の一覧。C# 15、F#、Rust との対応の検査と、C# 15 への移行の診断(0.6.0 で出荷)</summary>
/// <remarks>
/// 番号の帯: 0xx は analyzer と generator、1xx は suppressor、2xx は build、3xx は移行の提案と廃止の予告。
/// 0xx の 040〜059 と 3xx の 310〜329 は群の担当が足す分に空けてある
/// </remarks>
public static partial class Diagnostics
{
    /// <summary>TYPMOD025。C# の switch 文は網羅を確かめないので、default 節が throw だけの文を網羅の意図として確かめる</summary>
    public static readonly DiagnosticSpec ExhaustiveStatementMissesCase = Analyzer(
        "TYPMOD025",
        "default 節が throw だけの switch 文で、閉じた型の扱わない値を残すこと",
        DiagnosticLevel.Warning,
        "CS8509"
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD033。C# の switch 文は網羅を確かめないので、default 節の無い閉じた型の値の文を F# と Rust の match と同じく網羅として確かめる</summary>
    public static readonly DiagnosticSpec ClosedSwitchStatementNotExhaustive = Analyzer(
        "TYPMOD033",
        "default 節の無い閉じた型の値の switch 文で、扱わない case を残すこと",
        DiagnosticLevel.Error
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD026。C# 15 で union の case の値に当たる意味へ変わる</summary>
    public static readonly DiagnosticSpec UnionTypePatternBeforeCSharp15 = Analyzer(
        "TYPMOD026",
        "C# 15 より前の版での union の値への型の pattern の禁止",
        DiagnosticLevel.Error
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD027。Roslyn 5.12 が C# 15 より前の版で error にする</summary>
    public static readonly DiagnosticSpec UnionValuePatternBeforeCSharp15 = Analyzer(
        "TYPMOD027",
        "C# 15 より前の版での union への Value の property pattern",
        DiagnosticLevel.Warning
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD028。C# 15 の union の照合の CS8655 と同じ判定を、C# 15 より前の版と言語の union の Value の照合に当てる</summary>
    public static readonly DiagnosticSpec UnionNullUnhandled = Analyzer(
        "TYPMOD028",
        "null を取りうる case 型を持つ union の照合で null を扱わないこと",
        DiagnosticLevel.Warning,
        "CS8655"
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD029</summary>
    public static readonly DiagnosticSpec NeverValueCreated = Analyzer(
        "TYPMOD029",
        "Never と値を持たない struct の値を null、default、cast、引数なしの構築で作ることの禁止",
        DiagnosticLevel.Error
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD030</summary>
    public static readonly DiagnosticSpec CaseTypeMutable = Analyzer(
        "TYPMOD030",
        "閉じた型と union の case 型の書き込める field、property、indexer",
        DiagnosticLevel.Warning
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD031</summary>
    public static readonly DiagnosticSpec CaseEqualityByReference = Analyzer(
        "TYPMOD031",
        "閉じた型と union の case の record が参照で比べる member を持つこと",
        DiagnosticLevel.Warning
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD032</summary>
    public static readonly DiagnosticSpec ValueObjectStructDefault = Analyzer(
        "TYPMOD032",
        "struct の値オブジェクトの default と引数なしの構築の禁止",
        DiagnosticLevel.Error
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD034</summary>
    public static readonly DiagnosticSpec NonExhaustiveMatchWithoutRemainder = Analyzer(
        "TYPMOD034",
        "外の assembly で [NonExhaustive] を付けた型の、残りの arm の無い照合の禁止",
        DiagnosticLevel.Error
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD035</summary>
    public static readonly DiagnosticSpec NonExhaustiveConstruction = Analyzer(
        "TYPMOD035",
        "外の assembly で [NonExhaustive] を付けた class と struct の構築と分解の禁止",
        DiagnosticLevel.Error
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD205。古いコンパイラは analyzer を読み込まず、分析が黙って欠ける</summary>
    public static readonly DiagnosticSpec CompilerBelowSupportRange = Build(
        "TYPMOD205",
        "対応の下限の Roslyn 4.14 より古いコンパイラでの build の禁止",
        new Lifecycle.Shipped("0.6.0")
    );

    /// <summary>TYPMOD301</summary>
    public static readonly DiagnosticSpec UnionDeclarationMigratable = Analyzer(
        "TYPMOD301",
        "C# 15 の union 宣言に書き換えられる [Union] の宣言",
        DiagnosticLevel.Info
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD302</summary>
    public static readonly DiagnosticSpec UnionMatchingMigratable = Analyzer(
        "TYPMOD302",
        "C# 15 の union の照合に書き換えられる Value への照合",
        DiagnosticLevel.Info
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD303</summary>
    public static readonly DiagnosticSpec ClosedClassMigratable = Analyzer(
        "TYPMOD303",
        "C# 15 の closed に書き換えられる [Closed] abstract の宣言",
        DiagnosticLevel.Info
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD304</summary>
    public static readonly DiagnosticSpec UnionPartialConstructorFormRetired = Analyzer(
        "TYPMOD304",
        "廃止を予告中の partial コンストラクタの union 宣言の形",
        DiagnosticLevel.Warning
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD305</summary>
    public static readonly DiagnosticSpec ValueObjectRecordFormRetired = Analyzer(
        "TYPMOD305",
        "廃止を予告中の [ValueObject<T>] の record の値オブジェクトの形",
        DiagnosticLevel.Warning
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD306</summary>
    public static readonly DiagnosticSpec NestedUnionMatchingMigratable = Analyzer(
        "TYPMOD306",
        "C# 15 の一つの pattern に書き換えられる入れ子の Value への照合",
        DiagnosticLevel.Info
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD307</summary>
    public static readonly DiagnosticSpec UnionInterfaceConversionMigratable = Analyzer(
        "TYPMOD307",
        "C# 15 の union 変換に書き換えられる interface の case からの new による構築",
        DiagnosticLevel.Info
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };
}
