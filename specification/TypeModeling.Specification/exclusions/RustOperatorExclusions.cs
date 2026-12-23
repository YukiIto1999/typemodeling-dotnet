using static TypeModeling.Specification.ExclusionKind;

namespace TypeModeling.Specification;

/// <summary>Rust の演算子の式で、どの能力にも写さない節</summary>
public static partial class RustOperatorExclusions
{
    /// <summary>演算子の式の全体と、組み込みの型の演算子と多重定義</summary>
    public static readonly IReadOnlyList<Exclusion> Operators =
    [
        .. Excluding.Sections(
            RustSources.OperatorExpressions,
            GivenByCSharp,
            "C# の言語が組み込みの型の演算子の式を定め(C# 1.0)、利用者定義の型は operator の宣言で多重定義する(C# 1.0)。",
            "r-expr.operator",
            "r-expr.operator.syntax",
            "r-expr.operator.intro",
            "r-expr.operator.trait"
        ),
        .. Excluding.Sections(
            RustSources.OperatorExpressions,
            GivenByCSharp,
            "C# の単項の - と、bool の ! と整数の ~ が同じ意味を与え、operator - と operator ! と operator ~ で多重定義する(C# 1.0)。",
            "r-expr.negate",
            "r-expr.negate.syntax",
            "r-expr.negate.intro",
            "r-expr.negate.results"
        ),
        .. Excluding.Sections(
            RustSources.OperatorExpressions,
            GivenByCSharp,
            "C# の算術、bit、shift の二項演算子が同じ意味を与え(整数の除算は 0 へ丸め、剰余は被除数の符号、符号つきの >> は算術 shift)、operator + などで多重定義する(C# 1.0)。",
            "r-expr.arith-logic",
            "r-expr.arith-logic.syntax",
            "r-expr.arith-logic.intro",
            "r-expr.arith-logic.behavior"
        ),
        .. Excluding.Sections(
            RustSources.OperatorExpressions,
            GivenByCSharp,
            "C# の && と || が bool の論理積と論理和で、左の operand で結果が決まるときは右を評価しない(C# 1.0)。",
            "r-expr.bool-logic",
            "r-expr.bool-logic.syntax",
            "r-expr.bool-logic.intro",
            "r-expr.bool-logic.conditional-evaluation"
        ),
        .. Excluding.Sections(
            RustSources.OperatorExpressions,
            GivenByCSharp,
            "C# の言語が組み込みの型の比較の演算子を定め、利用者定義の型は operator == などで多重定義する(C# 1.0)。TypeModeling の型の演算子と等価と順序の一致は、各型の Equality と Ordering の能力が r-expr.cmp.behavior と r-expr.cmp.trait で写す。",
            "r-expr.cmp",
            "r-expr.cmp.syntax",
            "r-expr.cmp.intro"
        ),
        .. Excluding.Sections(
            RustSources.OperatorExpressions,
            NotTypeModeling,
            "比較の演算子を連ねる構文の規則。C# は自身の優先順位と結合の規則に従う(a == b == c は (a == b) == c)。",
            "r-expr.cmp.paren-chaining"
        ),
        .. Excluding.Sections(
            RustSources.OperatorExpressions,
            NotTypeModeling,
            "比較の演算子が operand を共有の借用で取る規則。C# は自身の規則に従い、operand を値で渡す(struct は写し、参照型は参照を渡す)。",
            "r-expr.cmp.place"
        ),
    ];

    /// <summary>整数の overflow</summary>
    public static readonly IReadOnlyList<Exclusion> Overflow =
    [
        .. Excluding.Sections(
            RustSources.OperatorExpressions,
            NotTypeModeling,
            "整数の演算の overflow の規則。C# は自身の checked と unchecked の文脈の規則に従う。",
            "r-expr.operator.int-overflow",
            "r-expr.operator.int-overflow.intro",
            "r-expr.operator.int-overflow.binary-arith",
            "r-expr.operator.int-overflow.unary-neg",
            "r-expr.operator.int-overflow.div",
            "r-expr.operator.int-overflow.shift"
        ),
    ];

    /// <summary>借用、raw pointer、参照外し</summary>
    public static readonly IReadOnlyList<Exclusion> BorrowAndDeref =
    [
        .. Excluding.Sections(
            RustSources.OperatorExpressions,
            NotTypeModeling,
            "& と &mut による借用と参照の規則。C# は自身の ref、in、ref readonly の規則に従う。",
            "r-expr.operator.borrow",
            "r-expr.operator.borrow.syntax",
            "r-expr.operator.borrow.intro",
            "r-expr.operator.borrow.result",
            "r-expr.operator.borrow.lifetime",
            "r-expr.operator.borrow.mut",
            "r-expr.operator.borrow.temporary",
            "r-expr.borrow.and-and-syntax"
        ),
        .. Excluding.Sections(
            RustSources.OperatorExpressions,
            NotTypeModeling,
            "&raw const と &raw mut による raw pointer の作成。C# は unsafe の文脈の & と pointer の規則に従う。",
            "r-expr.borrow.raw",
            "r-expr.borrow.raw.intro",
            "r-expr.borrow.raw.place",
            "r-expr.borrow.raw.result",
            "r-expr.borrow.raw.invalid-ref"
        ),
        .. Excluding.Sections(
            RustSources.OperatorExpressions,
            NotTypeModeling,
            "pointer、参照、Box と Deref trait の参照外し。C# は unsafe の文脈の * と pointer の規則に従い、Deref trait に当たる多重定義は無い。",
            "r-expr.deref",
            "r-expr.deref.syntax",
            "r-expr.deref.intro",
            "r-expr.deref.result",
            "r-expr.deref.mut",
            "r-expr.deref.box",
            "r-expr.deref.safety",
            "r-expr.deref.traits"
        ),
    ];
}
