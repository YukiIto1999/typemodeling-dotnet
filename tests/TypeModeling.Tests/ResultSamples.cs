using System.Globalization;
using CsCheck;
using TypeModeling.Domain;

namespace TypeModeling.Tests;

/// <summary>Result の法則の検証に使う値と生成器</summary>
internal static class ResultSamples
{
    /// <summary>成功と失敗を同じ程度に混ぜる生成器</summary>
    internal static readonly Gen<Result<int, string>> Results = Gen.Select(
        Gen.Bool,
        Gen.Int[-50, 50],
        Make
    );

    /// <summary>非同期の版を同期の版と照らす固定の Result</summary>
    internal static readonly Result<int, string>[] Fixed =
    [
        Make(false, 3),
        Make(true, -3),
        Make(true, 0),
        Make(true, 4),
        Make(false, 120),
    ];

    /// <summary>成功か値を文字列にした失敗の Result</summary>
    /// <param name="succeeded">成功にするか</param>
    /// <param name="value">成功の値か失敗の文字列の元</param>
    /// <returns>成功のときの値の成功か失敗のときの "e" と値をつないだ失敗</returns>
    internal static Result<int, string> Make(bool succeeded, int value) =>
        succeeded
            ? Result.Succeeded(value)
            : Result.Failed("e" + value.ToString(CultureInfo.InvariantCulture));
}
