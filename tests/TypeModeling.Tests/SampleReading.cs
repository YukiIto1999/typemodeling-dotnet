using System.Runtime.CompilerServices;

namespace TypeModeling.Tests.Samples;

/// <summary>値型・Nullable・参照型・値型を boxing して持てる interface を case に持つテスト専用の生成 union</summary>
/// <remarks>generator が値型の case を boxing せずに保持し HasValue と TryGetValue を足す検証対象</remarks>
[Union]
public readonly partial struct SampleReading
{
    /// <summary>整数の読み取り値</summary>
    /// <param name="value">case の値</param>
    partial void Case(int value);

    /// <summary>欠けうる長整数の読み取り値</summary>
    /// <param name="value">case の値
    /// null のときは値を持たない形</param>
    partial void Case(long? value);

    /// <summary>文字列の読み取り値</summary>
    /// <param name="value">case の値</param>
    partial void Case(string value);

    /// <summary>比較できる任意の読み取り値</summary>
    /// <param name="value">case の値
    /// 値型のときは boxing した値</param>
    partial void Case(IComparable value);
}

/// <summary>型引数の case と参照型の case を持つテスト専用の生成 union</summary>
/// <typeparam name="T">型引数の case 型</typeparam>
[Union]
public readonly partial struct SampleHolder<T>
{
    /// <summary>型引数の case の値</summary>
    /// <param name="value">case の値</param>
    partial void Case(T value);

    /// <summary>文字列の case の値</summary>
    /// <param name="value">case の値</param>
    partial void Case(string value);
}
