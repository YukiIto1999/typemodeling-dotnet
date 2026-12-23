namespace TypeModeling.Specification;

/// <summary>TypeModeling の診断の一覧。Result と Option の群が足す診断(TYPMOD050〜054、320〜324)</summary>
public static partial class Diagnostics
{
    /// <summary>
    /// TYPMOD050。Result と Option は型引数に依らず IComparable と比較の演算子を持つので、
    /// 比較できない型引数では比べた時に例外を投げる。F# の comparison の制約と Rust の Ord の境界に当たる検査を build の時に行う
    /// </summary>
    public static readonly DiagnosticSpec IncomparableResultOrOptionOrdering = Analyzer(
        "TYPMOD050",
        "比較できない型引数を持つ Result と Option の順序の比較",
        DiagnosticLevel.Error
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };
}
