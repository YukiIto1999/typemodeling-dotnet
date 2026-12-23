using TypeModeling.Domain;

namespace TypeModeling.Tests.Samples;

/// <summary>空白だけでない文字列を包む、比較できる class の値オブジェクト</summary>
[ValueObject, Comparable]
public sealed partial class SampleLabel
{
    /// <summary>空白だけでない文字列の検証</summary>
    /// <param name="value">検証していない文字列</param>
    /// <returns>ラベルか、空白だけの失敗</returns>
    public static Result<SampleLabel, string> Parse(string value) =>
        string.IsNullOrWhiteSpace(value) ? Result.Failed("blank") : Result.Succeeded(new SampleLabel(value));
}

/// <summary>任意の整数を包む、比較できる struct の値オブジェクト</summary>
[ValueObject, Comparable]
public readonly partial struct SampleLevel
{
    /// <summary>整数の受け入れ</summary>
    /// <param name="value">水準の整数</param>
    /// <returns>常に成功する水準</returns>
    public static Result<SampleLevel, string> Parse(int value) => Result.Succeeded(new SampleLevel(value));
}

/// <summary>負でない整数を包む、単位の付いた struct の値オブジェクト</summary>
[ValueObject, Quantity]
public readonly partial struct SampleDistance
{
    /// <summary>負でない距離の検証</summary>
    /// <param name="value">検証していない距離</param>
    /// <returns>距離か、負の値の失敗</returns>
    public static Result<SampleDistance, string> Parse(int value) =>
        value < 0 ? Result.Failed("negative") : Result.Succeeded(new SampleDistance(value));
}
