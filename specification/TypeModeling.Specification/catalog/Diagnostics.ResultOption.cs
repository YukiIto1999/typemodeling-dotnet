namespace TypeModeling.Specification;

/// <summary>TypeModeling の診断の一覧
/// Result と Option の群が足す診断(TYPMOD050・320〜324)</summary>
public static partial class Diagnostics
{
    /// <summary>
    /// TYPMOD050
    /// Result と Option の型引数に依らない IComparable と比較の演算子
    /// 比較できない型引数での比べた時の例外
    /// F# の comparison の制約と Rust の Ord の境界に当たる build の時の検査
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
