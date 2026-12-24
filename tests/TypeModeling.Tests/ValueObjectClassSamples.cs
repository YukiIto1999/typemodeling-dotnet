using TypeModeling.Domain;

namespace TypeModeling.Tests.Samples;

/// <summary>空白だけでない文字列を包む比較できる class の値オブジェクト</summary>
[ValueObject, Comparable]
public sealed partial class SampleLabel
{
    /// <summary>空白だけでない文字列の検証</summary>
    /// <param name="value">検証していない文字列</param>
    /// <returns>ラベルか空白だけの失敗</returns>
    public static Result<SampleLabel, string> Parse(string value) =>
        string.IsNullOrWhiteSpace(value)
            ? Result.Failed("blank")
            : Result.Succeeded(new SampleLabel(value));
}

/// <summary>任意の整数を包む比較できる struct の値オブジェクト</summary>
[ValueObject, Comparable]
public readonly partial struct SampleLevel
{
    /// <summary>整数の受け入れ</summary>
    /// <param name="value">水準の整数</param>
    /// <returns>常に成功する水準</returns>
    public static Result<SampleLevel, string> Parse(int value) =>
        Result.Succeeded(new SampleLevel(value));
}

/// <summary>負でない整数を包む単位の付いた struct の値オブジェクト</summary>
[ValueObject, Quantity]
public readonly partial struct SampleDistance
{
    /// <summary>負でない距離の検証</summary>
    /// <param name="value">検証していない距離</param>
    /// <returns>距離か負の値の失敗</returns>
    public static Result<SampleDistance, string> Parse(int value) =>
        value < 0 ? Result.Failed("negative") : Result.Succeeded(new SampleDistance(value));
}

/// <summary>下限が上限を超えない整数の範囲を表す比較できる複数 field の class の値オブジェクト</summary>
[ValueObject, Comparable]
public sealed partial class SampleRange
{
    /// <summary>下限と上限の組み合わせの検証</summary>
    /// <param name="low">下限</param>
    /// <param name="high">上限</param>
    /// <returns>範囲か下限が上限を超える失敗</returns>
    public static Result<SampleRange, string> Parse(int low, int high) =>
        low > high ? Result.Failed("inverted") : Result.Succeeded(new SampleRange(low, high));
}

/// <summary>名前と省ける順位を持つ複数 field の struct の値オブジェクト</summary>
[ValueObject]
public readonly partial struct SampleEntry
{
    /// <summary>空白だけでない名前の検証</summary>
    /// <param name="name">名前</param>
    /// <param name="rank">順位
    /// 無いときは null</param>
    /// <returns>項目か空白だけの名前の失敗</returns>
    public static Result<SampleEntry, string> Parse(string name, int? rank) =>
        string.IsNullOrWhiteSpace(name)
            ? Result.Failed("blank")
            : Result.Succeeded(new SampleEntry(name, rank));
}

/// <summary>JSON の object として読み書きする座標</summary>
/// <param name="X">横の位置</param>
/// <param name="Y">縦の位置</param>
public sealed record SampleCoordinates(int X, int Y);

/// <summary>JSON の object を基底値に持つ class の値オブジェクト</summary>
[ValueObject]
public sealed partial class SampleSpot
{
    /// <summary>座標の受け入れ</summary>
    /// <param name="value">地点の座標</param>
    /// <returns>常に成功する地点</returns>
    public static Result<SampleSpot, string> Parse(SampleCoordinates value) =>
        Result.Succeeded(new SampleSpot(value));
}

/// <summary>名前と JSON の object の座標を持つ複数 field の class の値オブジェクト</summary>
[ValueObject]
public sealed partial class SamplePin
{
    /// <summary>空白だけでない名前の検証</summary>
    /// <param name="name">名前</param>
    /// <param name="at">座標</param>
    /// <returns>目印か空白だけの名前の失敗</returns>
    public static Result<SamplePin, string> Parse(string name, SampleCoordinates at) =>
        string.IsNullOrWhiteSpace(name)
            ? Result.Failed("blank")
            : Result.Succeeded(new SamplePin(name, at));
}
