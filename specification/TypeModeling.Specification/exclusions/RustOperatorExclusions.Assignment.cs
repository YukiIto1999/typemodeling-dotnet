using static TypeModeling.Specification.ExclusionKind;

namespace TypeModeling.Specification;

public static partial class RustOperatorExclusions
{
    /// <summary>代入、分解の代入、複合代入</summary>
    public static readonly IReadOnlyList<Exclusion> Assignment =
    [
        .. Excluding.Sections(
            RustSources.OperatorExpressions,
            NotTypeModeling,
            "変数と place への代入の規則(評価の順、元の値の drop、写しと move、unit の結果)。C# は自身の代入の規則に従う(代入の式は代入した値を返す)。",
            "r-expr.assign",
            "r-expr.assign.syntax",
            "r-expr.assign.intro",
            "r-expr.assign.assignee",
            "r-expr.assign.behavior-basic",
            "r-expr.assign.behavior-destructuring",
            "r-expr.assign.basic",
            "r-expr.assign.evaluation-order",
            "r-expr.assign.destructuring-order",
            "r-expr.assign.drop-target",
            "r-expr.assign.behavior",
            "r-expr.assign.result"
        ),
        .. Excluding.Sections(
            RustSources.OperatorExpressions,
            NotTypeModeling,
            "既にある変数への分解の代入の規則(脱糖、一時値の scope、破棄)。C# は自身の分解の代入 (a, b) = (b, a); と Deconstruct と _ の規則に従う(C# 7.0)。",
            "r-expr.assign.destructure",
            "r-expr.assign.destructure.intro",
            "r-expr.assign.destructure.assignee",
            "r-expr.assign.destructure.irrefutable",
            "r-expr.assign.destructure.repeat-ident",
            "r-expr.assign.destructure.discard-value",
            "r-expr.assign.destructure.default-binding",
            "r-expr.assign.destructure.tmp-scopes",
            "r-expr.assign.destructure.tmp-ext"
        ),
        .. Excluding.Sections(
            RustSources.OperatorExpressions,
            NotTypeModeling,
            "複合代入の place、評価の順、多重定義の規則。C# は自身の複合代入の規則に従う(x += y は x = x + y で、C# 14 から利用者定義の operator += を持てる)。",
            "r-expr.compound-assign",
            "r-expr.compound-assign.syntax",
            "r-expr.compound-assign.intro",
            "r-expr.compound-assign.place",
            "r-expr.compound-assign.no-value",
            "r-expr.compound-assign.operand-order",
            "r-expr.compound-assign.primitives",
            "r-expr.compound-assign.trait",
            "r-expr.compound-assign.result"
        ),
    ];
}
