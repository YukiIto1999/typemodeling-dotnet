using CsCheck;
using TUnit.Core;
using TypeModeling.Domain;
using TypeModeling.Specification;

namespace TypeModeling.Tests;

/// <summary>Option と Result と null を取りうる値と入れ子の Option の間の変換の property 検証</summary>
public sealed class OptionConversionLaws
{
    private static readonly Gen<Result<int, string>> Results = Gen.Select(
        Gen.Bool,
        Gen.Int[-50, 50],
        (succeeded, value) => Make(succeeded, value)
    );

    private static Result<int, string> Make(bool succeeded, int value) =>
        succeeded ? Result.Succeeded(value) : Result.Failed("failure " + value);

    /// <summary>ToResult の Some の成功への写しと None の与えた失敗への写し
    /// None のときだけの失敗を作る関数の呼び出し</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.ToResult))]
    public void ToResult_maps_Some_to_success_and_None_to_the_given_failure()
    {
        OptionSamples.Options.Sample(option =>
        {
            var calls = 0;
            var lazy = option.ToResult(() =>
            {
                calls++;
                return "missing";
            });
            Result<int, string> expected = option.IsNone(out var value)
                ? Result.Failed("missing")
                : Result.Succeeded(value);
            return option.ToResult("missing") == expected
                && lazy == expected
                && calls == (option.IsNone(out _) ? 1 : 0);
        });
    }

    /// <summary>参照型の null の None への写しと他の値の Some への写しと ToNullable での復元</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.NullInterop))]
    public void Reference_null_maps_to_None_and_round_trips()
    {
        Gen.String.Null()
            .Sample(text =>
            {
                var option = text.ToOption();
                return option.IsNone(out var held) == text is null
                    && (text is null || held == text)
                    && option.ToNullable() == text;
            });
    }

    /// <summary>値型の null の None への写しと他の値の Some への写しと ToNullable での復元</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.NullInterop))]
    public void Value_null_maps_to_None_and_round_trips()
    {
        Gen.Select(Gen.Bool, Gen.Int, (has, value) => has ? value : (int?)null)
            .Sample(number =>
            {
                var option = number.ToOption();
                return option.IsNone(out var held) == !number.HasValue
                    && (!number.HasValue || held == number.Value)
                    && option.ToNullable() == number;
            });
    }

    /// <summary>Flatten の外側と内側がともに Some のときだけの Some の返却</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Flatten))]
    public void Flatten_is_Some_only_when_both_layers_are_Some()
    {
        Gen.Bool.Select(OptionSamples.Options)
            .Sample(
                (outerSome, inner) =>
                {
                    Option<Option<int>> nested = outerSome ? Option.Some(inner) : Option.None;
                    return nested.Flatten() == (outerSome ? inner : OptionSamples.None)
                        && nested.Flatten() == nested.Bind(item => item);
                }
            );
    }

    /// <summary>Option の Transpose の写し
    /// None から Succeeded(None)
    /// Some(Succeeded(x)) から Succeeded(Some(x))
    /// Some(Failed(e)) から Failed(e)</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Transpose))]
    public void Option_Transpose_swaps_the_layers()
    {
        Gen.Bool.Select(Results)
            .Sample(
                (outerSome, inner) =>
                {
                    Option<Result<int, string>> option = outerSome
                        ? Option.Some(inner)
                        : Option.None;
                    Result<Option<int>, string> expected = !outerSome
                        ? Result.Succeeded<Option<int>>(Option.None)
                        : inner.Match(
                            value =>
                                (Result<Option<int>, string>)
                                    Result.Succeeded<Option<int>>(Option.Some(value)),
                            failure => Result.Failed(failure)
                        );
                    return option.Transpose() == expected
                        && option.Transpose().Transpose() == option;
                }
            );
    }

    /// <summary>ToOption の成功の値の Some への写しと ToFailureOption の失敗の値の Some への写し</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.ToOption))]
    public void ToOption_and_ToFailureOption_keep_one_side()
    {
        Results.Sample(result =>
        {
            var succeeded = !result.IsFailed(out var failure, out var value);
            return result.ToOption() == (succeeded ? Option.Some(value) : OptionSamples.None)
                && result.ToFailureOption()
                    == (succeeded ? (Option<string>)Option.None : Option.Some(failure.Failure));
        });
    }

    /// <summary>Result の Transpose の写し
    /// Succeeded(None) から None
    /// Succeeded(Some(x)) から Some(Succeeded(x))
    /// Failed(e) から Some(Failed(e))</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Transpose))]
    public void Result_Transpose_swaps_the_layers()
    {
        Gen.Bool.Select(OptionSamples.Options, Gen.Int)
            .Sample(
                (succeeded, inner, failure) =>
                {
                    Result<Option<int>, string> result = succeeded
                        ? Result.Succeeded(inner)
                        : Result.Failed("failure " + failure);
                    Option<Result<int, string>> expected = !succeeded
                        ? Option.Some<Result<int, string>>(Result.Failed("failure " + failure))
                        : inner.Map(value => (Result<int, string>)Result.Succeeded(value));
                    return result.Transpose() == expected
                        && result.Transpose().Transpose() == result;
                }
            );
    }
}
