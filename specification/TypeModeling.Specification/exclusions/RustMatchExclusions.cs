using static TypeModeling.Specification.ExclusionKind;

namespace TypeModeling.Specification;

/// <summary>Rust の match 式で、どの能力にも写さない節</summary>
public static class RustMatchExclusions
{
    /// <summary>照合する値の型と評価</summary>
    public static readonly IReadOnlyList<Exclusion> Scrutinee =
    [
        .. Excluding.Sections(
            RustSources.MatchExpressions,
            GivenByCSharp,
            "C# は入力の型の値に合いえない型の pattern を error にする(CS8121、7.0)。union の値に case の型の pattern を当てる規則は Union.Matching が扱う。",
            "r-expr.match.scrutinee-constraint"
        ),
        .. Excluding.Sections(
            RustSources.MatchExpressions,
            GivenByCSharp,
            "C# の switch は入力を一度だけ評価し、書いた順で最初に合う arm を選んで、その pattern の変数を束縛する(7.0 の switch 文の pattern、8 の switch 式)。",
            "r-expr.match.scrutinee-value"
        ),
        .. Excluding.Sections(
            RustSources.MatchExpressions,
            NotTypeModeling,
            "place 式と値の式の区別、一時の場所、場所からの move は所有の規則で、型のモデル化でない。C# の switch は入力の値を一度だけ評価して照合する(C# の規則に従う)。照合した値を move で消費する affine な typestate の代替と制約は RustPatternExclusions.BindingModes が書く。",
            "r-expr.match.scrutinee-behavior",
            "r-expr.match.scrutinee-place"
        ),
    ];

    /// <summary>arm の変数と guard の借用</summary>
    public static readonly IReadOnlyList<Exclusion> ArmVariables =
    [
        .. Excluding.Sections(
            RustSources.MatchExpressions,
            NotTypeModeling,
            "変数の scope は型のモデル化でない。C# の pattern の変数は case の節か arm の when と式を scope にする(C# の規則に従う)。",
            "r-expr.match.pattern-vars"
        ),
        .. Excluding.Sections(
            RustSources.MatchExpressions,
            NotTypeModeling,
            "束縛の move と参照、guard の間の共有の借用は所有と借用の規則で、型のモデル化でない。C# の when は入力を写した変数を読み、変更も禁じない(C# の規則に従う)。束縛した値を move で消費する affine な typestate の代替と制約は RustPatternExclusions.BindingModes が書く。",
            "r-expr.match.pattern-var-binding",
            "r-expr.match.guard.shared-ref",
            "r-expr.match.guard.no-mutation"
        ),
    ];

    /// <summary>match 式の型と発散</summary>
    public static readonly IReadOnlyList<Exclusion> ExpressionType =
    [
        .. Excluding.Sections(
            RustSources.MatchExpressions,
            GivenByCSharp,
            "C# の switch 式の型は arm の式の最良の共通の型か、目標の型である(8)。8 より前は switch 式が無い。",
            "r-expr.match.type"
        ),
        .. Excluding.Sections(
            RustSources.MatchExpressions,
            GivenByCSharp,
            "C# の到達の解析は、全ての節が throw で終わる switch 文の後を到達できないとし、switch 式の arm は throw 式で書ける(7.0 の throw 式、8 の switch 式)。",
            "r-expr.match.diverging"
        ),
    ];

    /// <summary>arm の属性</summary>
    public static readonly IReadOnlyList<Exclusion> Attributes =
    [
        .. Excluding.Sections(
            RustSources.MatchExpressions,
            NotTypeModeling,
            "arm の条件付きコンパイルと lint の属性は型のモデル化でない。C# は switch の arm に属性を書けず、#if と #pragma warning を使う(C# の規則に従う)。",
            "r-expr.match.attributes",
            "r-expr.match.attributes.outer",
            "r-expr.match.attributes.inner"
        ),
    ];
}
