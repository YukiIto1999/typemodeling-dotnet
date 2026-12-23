namespace TypeModeling.Specification;

/// <summary>担当 A(網羅・union・閉じた class・閉じた enum)が足した診断</summary>
public static partial class Diagnostics
{
    /// <summary>
    /// TYPMOD040
    /// 閉じた class の仕様が禁じるもの: 派生が全て sealed か閉じた階層では実装しない interface への明示の変換
    /// Roslyn 5.12 の未実装のためのライブラリの形と言語の形の両方へのこの診断の当たり
    /// </summary>
    public static readonly DiagnosticSpec ClosedClassInterfaceConversion = Analyzer(
        "TYPMOD040",
        "閉じた階層のどの型も実装しない interface への変換の禁止",
        DiagnosticLevel.Error,
        "CS0030"
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };
}
