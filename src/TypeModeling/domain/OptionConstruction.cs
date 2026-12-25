using System.Diagnostics.CodeAnalysis;

namespace TypeModeling.Domain;

/// <summary>型引数を推論させる Option の case の構築</summary>
[SuppressMessage(
    "Naming",
    "CA1716:Identifiers should not match keywords",
    Justification = "F# と Rust に揃えた仕様の型の名前(Option.Type)である。VB の Option 文との衝突は、VB の利用者が [Option] と括って避けられる。"
)]
public static class Option
{
    /// <summary>値を持たない case</summary>
    /// <remarks>どの値の型の Option への変換も可能な値</remarks>
    public static None None => default;

    /// <summary>値を持つ Option の構築</summary>
    /// <remarks>
    /// case の型でなく Option での返却
    /// 理由: 値だけから決まる Option の型引数
    /// 用途: 組み合わせの method と lambda の戻り値での型推論
    /// </remarks>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="value">持つ値</param>
    /// <returns>値を持つ Option</returns>
    public static Option<T> Some<T>(T value) => new(new Some<T>(value));
}
