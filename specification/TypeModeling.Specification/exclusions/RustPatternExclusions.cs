using static TypeModeling.Specification.ExclusionKind;

namespace TypeModeling.Specification;

/// <summary>Rust のパターンで、どの能力にも写さない節</summary>
public static partial class RustPatternExclusions
{
    /// <summary>リテラルの pattern</summary>
    public static readonly IReadOnlyList<Exclusion> Literals =
    [
        .. Excluding.Sections(
            RustSources.Patterns,
            GivenByCSharp,
            "C# の定数 pattern がリテラルと負の数の定数の値にちょうど合い、常に反駁できる(7.0)。union の case の中で使うときも C# の規則のままで、union の値への当て方は Union.Matching が扱う。",
            "r-patterns.literal",
            "r-patterns.literal.syntax",
            "r-patterns.literal.intro",
            "r-patterns.literal.refutable"
        ),
    ];

    /// <summary>範囲の pattern</summary>
    public static readonly IReadOnlyList<Exclusion> Ranges =
    [
        .. Excluding.Sections(
            RustSources.Patterns,
            GivenByCSharp,
            "C# の関係 pattern(>= a、< b、<= b)と and pattern(>= a and < b、>= a and <= b)が同じ範囲の値に合う(9)。9 より前は関係 pattern が無く、when の guard で比べる。",
            "r-patterns.range",
            "r-patterns.range.syntax",
            "r-patterns.range.intro",
            "r-patterns.range.exclusive",
            "r-patterns.range.inclusive",
            "r-patterns.range.from",
            "r-patterns.range.to-exclusive",
            "r-patterns.range.to-inclusive"
        ),
        .. Excluding.Sections(
            RustSources.Patterns,
            GivenByCSharp,
            "C# の関係 pattern の値は定数の式(負の数、const の名前を含む)で、整数、浮動小数点、decimal、char、enum の型に限り、入力の型の値として比べる(9)。9 より前は関係 pattern が無い。",
            "r-patterns.range.bound",
            "r-patterns.range.constraint-bound-path",
            "r-patterns.range.type",
            "r-patterns.range.path-value",
            "r-patterns.range.literal-value",
            "r-patterns.range.negation"
        ),
        .. Excluding.Sections(
            RustSources.Patterns,
            GivenByCSharp,
            "C# は合う値の無い pattern を、switch の arm では到達できない error(CS8510)、is では合いえない error(CS8518)にする(9 の関係 pattern と and pattern から)。",
            "r-patterns.range.constraint-nonempty"
        ),
        .. Excluding.Sections(
            RustSources.Patterns,
            GivenByCSharp,
            "C# は NaN を値とする関係 pattern を error にする(CS8782、9)。9 より前は関係 pattern が無い。",
            "r-patterns.range.float-restriction"
        ),
        .. Excluding.Sections(
            RustSources.Patterns,
            GivenByCSharp,
            "C# の網羅の判定は整数の型の関係 pattern を値の範囲で数え、型の最小から最大までを覆う arm の組を網羅とする(9)。b switch { < 128 => …, >= 128 => … } は byte で網羅になる。9 より前は関係 pattern が無い。",
            "r-patterns.range.refutable",
            "r-patterns.range.refutable-integer"
        ),
        .. Excluding.Sections(
            RustSources.Patterns,
            NotTypeModeling,
            "文字の型の値の集合は型のモデル化でない。C# の char は UTF-16 の code unit で、網羅は surrogate を含む '\\u0000' から '\\uFFFF' までで数える(C# の規則に従う)。",
            "r-patterns.range.refutable-char"
        ),
        .. Excluding.Sections(
            RustSources.Patterns,
            GivenByCSharp,
            "C# は list pattern の中の要素の範囲を関係 pattern で書き([>= 1, _])、.. は残りの要素を表す slice pattern にだけ使うので、範囲を括弧で囲む規則が要らない(9 の関係 pattern、11 の list pattern)。11 より前は list pattern が無い。",
            "r-patterns.range.constraint-slice",
            "r-patterns.slice.restriction"
        ),
    ];

    /// <summary>括弧の pattern</summary>
    public static readonly IReadOnlyList<Exclusion> Grouping =
    [
        .. Excluding.Sections(
            RustSources.Patterns,
            GivenByCSharp,
            "C# の括弧の pattern が and、or、not の結合を決める(9)。9 より前は組み合わせの pattern も括弧の pattern も無い。",
            "r-patterns.paren",
            "r-patterns.paren.syntax",
            "r-patterns.paren.intro"
        ),
    ];

    /// <summary>配列への slice pattern</summary>
    public static readonly IReadOnlyList<Exclusion> Arrays =
    [
        .. Excluding.Sections(
            RustSources.Patterns,
            Declined,
            "長さを型に持つ配列は与えない。C# の配列の型は長さを持たないので、list pattern は要素の数を網羅に数えない。決まった数の成分は位置の成分を持つ record か tuple で書き、位置 pattern (_, _, _) で網羅する。",
            "r-patterns.slice.refutable-array"
        ),
    ];

    /// <summary>定数の pattern</summary>
    public static readonly IReadOnlyList<Exclusion> Constants =
    [
        .. Excluding.Sections(
            RustSources.Patterns,
            GivenByCSharp,
            "C# の定数 pattern はコンパイル時の定数(整数、浮動小数点、decimal、char、bool、string、enum、null)だけを許し、組み込みの等価で比べる(7.0)。利用者の型の等価と、型引数に依る値は pattern に書けない。",
            "r-patterns.const",
            "r-patterns.const.partial-eq",
            "r-patterns.const.primitive",
            "r-patterns.const.exhaustive",
            "r-patterns.const.generic"
        ),
        .. Excluding.Sections(
            RustSources.Patterns,
            NotTypeModeling,
            "参照、raw pointer、可変の static は型のモデル化でない。C# の定数 pattern は const の定数だけを許し、参照、pointer、static の field の値は書けない(C# の規則に従う)。",
            "r-patterns.const.ref",
            "r-patterns.const.pointer",
            "r-patterns.const.immutable"
        ),
        .. Excluding.Sections(
            RustSources.Patterns,
            NotTypeModeling,
            "浮動小数点の値の比べ方は型のモデル化でない。C# の定数 pattern は double.NaN も許し、NaN の値に合う(C# の規則に従う)。",
            "r-patterns.const.float"
        ),
    ];
}
