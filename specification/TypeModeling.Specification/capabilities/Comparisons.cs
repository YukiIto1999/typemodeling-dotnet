namespace TypeModeling.Specification;

/// <summary>等価と順序の能力が共有する比較の演算子の節</summary>
internal static class Comparisons
{
    /// <summary>比較の演算子を等価と順序の method に結ぶ節</summary>
    public static SectionRef Behavior =>
        new(RustSources.OperatorExpressions, "r-expr.cmp.behavior");

    /// <summary>比較の多重定義を型の比べ方として generic な関数が前提にする節</summary>
    public static SectionRef Trait => new(RustSources.OperatorExpressions, "r-expr.cmp.trait");
}
