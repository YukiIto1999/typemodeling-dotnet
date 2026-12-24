using CsCheck;
using TUnit.Core;
using TypeModeling.Domain;
using TypeModeling.Specification;

namespace TypeModeling.Tests;

/// <summary>Zip による結果の組合せの property 検証</summary>
public sealed partial class ResultAggregationLaws
{
    /// <summary>Zip の成功値の組合せと両方の失敗の収集</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Accumulate))]
    public void Zip_combines_successes_and_collects_both_failures()
    {
        Gen.Int[-3, 3]
            .Select(Gen.Int[-3, 3])
            .Sample(
                (first, second) =>
                {
                    var zipped = Parse(first).Zip(Parse(second), (left, right) => left * right);
                    var failures = new[] { first, second }
                        .Where(value => value < 0)
                        .Select(value => $"negative {value}")
                        .ToArray();
                    return failures.Length == 0
                        ? zipped == Result.Succeeded(first * second)
                        : zipped.Value is Failed<NonEmptyList<string>> { Failure: var collected }
                            && collected.SequenceEqual(failures);
                }
            );
    }

    /// <summary>三つから八つの Zip の成功値の組合せと引数の順の全ての失敗の収集</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Accumulate))]
    public void Zip_of_three_to_eight_results_collects_every_failure_in_argument_order()
    {
        Gen.Int[-3, 3]
            .Array[8]
            .Sample(values =>
            {
                var r = values.Select(Parse).ToArray();
                Result<int, NonEmptyList<string>>[] zipped =
                [
                    r[0].Zip(r[1], r[2], (a, b, c) => a + b + c),
                    r[0].Zip(r[1], r[2], r[3], (a, b, c, d) => a + b + c + d),
                    r[0].Zip(r[1], r[2], r[3], r[4], (a, b, c, d, e) => a + b + c + d + e),
                    r[0]
                        .Zip(r[1], r[2], r[3], r[4], r[5], (a, b, c, d, e, f) =>
                            a + b + c + d + e + f
                        ),
                    r[0]
                        .Zip(r[1], r[2], r[3], r[4], r[5], r[6], (a, b, c, d, e, f, g) =>
                            a + b + c + d + e + f + g
                        ),
                    r[0]
                        .Zip(r[1], r[2], r[3], r[4], r[5], r[6], r[7], (a, b, c, d, e, f, g, h) =>
                            a + b + c + d + e + f + g + h
                        ),
                ];
                return zipped
                    .Select(
                        (result, index) =>
                            CombinesOrCollects(result, values.Take(index + 3).ToArray())
                    )
                    .All(holds => holds);
            });
    }

    private static bool CombinesOrCollects(Result<int, NonEmptyList<string>> result, int[] values)
    {
        var failures = values
            .Where(value => value < 0)
            .Select(value => $"negative {value}")
            .ToArray();
        return failures.Length == 0
            ? result == Result.Succeeded(values.Sum())
            : result.Value is Failed<NonEmptyList<string>> { Failure: var collected }
                && collected.SequenceEqual(failures);
    }
}
