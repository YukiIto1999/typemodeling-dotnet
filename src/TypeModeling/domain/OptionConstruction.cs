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

    /// <summary>値を持つ case の構築</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="value">持つ値</param>
    /// <returns>どの Option にも変換できる値を持つ case</returns>
    public static Some<T> Some<T>(T value) => new(value);
}
