namespace TypeModeling.Specification;

/// <summary>TypeModeling の診断の一覧
/// 値オブジェクト・データ型の形・生成の属性の診断</summary>
/// <remarks>担当 C の帯: 055〜059・325〜329・206〜209
/// 複数 field の値オブジェクトの 051〜054</remarks>
public static partial class Diagnostics
{
    /// <summary>TYPMOD051
    /// 複数 field の値オブジェクトの property の名前の Parse の引数の名前からの作成
    /// 型の名前・生成する member・他の引数と重なるために property にならない名前</summary>
    public static readonly DiagnosticSpec ValueObjectFieldName = Analyzer(
        "TYPMOD051",
        "複数 field の値オブジェクトの、property の名前にならない Parse の引数",
        DiagnosticLevel.Error
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD055
    /// Rust の derive(PartialOrd, Ord) が順序を持たない field を compile error にするのに当たる診断</summary>
    public static readonly DiagnosticSpec ComparableWithoutOrder = Analyzer(
        "TYPMOD055",
        "[Comparable] の型の、順序を持たない member と宣言の順を持たない case",
        DiagnosticLevel.Error
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD056
    /// F# の単位が付く型: 浮動小数点と整数と decimal の型だけ</summary>
    public static readonly DiagnosticSpec QuantityOverNonNumber = Analyzer(
        "TYPMOD056",
        "数でない基底値を持つ [Quantity] の値オブジェクトの禁止",
        DiagnosticLevel.Error
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD057
    /// TYPMOD031 と同じ穴の record でない [Equatable] の型での報告</summary>
    public static readonly DiagnosticSpec EquatableMemberByReference = Analyzer(
        "TYPMOD057",
        "[Equatable] の型が参照で比べる member を持つこと",
        DiagnosticLevel.Warning
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD059
    /// generator が sealed と基底型を補えないために case にならず網羅から黙って漏れる宣言</summary>
    public static readonly DiagnosticSpec NestedCaseNotCompletable = Analyzer(
        "TYPMOD059",
        "閉じた型の中の、基底型を補えない入れ子の partial の case の宣言",
        DiagnosticLevel.Error
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };

    /// <summary>TYPMOD325</summary>
    public static readonly DiagnosticSpec EquatableClassMigratable = Analyzer(
        "TYPMOD325",
        "C# 9 の record に書き換えられる [Equatable] の class とそれを case に持つ閉じた class",
        DiagnosticLevel.Info
    ) with
    {
        Lifecycle = new Lifecycle.Shipped("0.6.0"),
    };
}
