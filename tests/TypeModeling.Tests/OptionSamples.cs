using CsCheck;
using TypeModeling.Domain;

namespace TypeModeling.Tests;

/// <summary>Option の法則の検証に使う値と生成器</summary>
internal static class OptionSamples
{
    /// <summary>None と Some を同じ程度に混ぜる生成器</summary>
    internal static readonly Gen<Option<int>> Options = Gen.Select(
        Gen.Bool,
        Gen.Int[-50, 50],
        Make
    );

    /// <summary>非同期の版を同期の版と照らす固定の Option</summary>
    internal static readonly Option<int>[] Fixed =
    [
        Option.None,
        Option.Some(-3),
        Option.Some(0),
        Option.Some(4),
        Option.Some(7),
    ];

    /// <summary>型引数を決めた None</summary>
    internal static Option<int> None => Option.None;

    private static Option<int> Make(bool some, int value) =>
        some ? Option.Some(value) : Option.None;
}
