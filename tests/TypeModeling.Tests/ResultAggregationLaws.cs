using CsCheck;
using TypeModeling.Domain;
using TypeModeling.Specification;
using TUnit.Core;

namespace TypeModeling.Tests;

/// <summary>query 式と、結果の並びの束ねの property 検証</summary>
public sealed class ResultAggregationLaws
{
    private static Result<int, string> Parse(int value) =>
        value >= 0 ? Result.Succeeded(value) : Result.Failed($"negative {value}");

    /// <summary>query 式の成功の連結と、最初の失敗の伝播</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.EarlyReturn))]
    public void Query_expressions_combine_successes_and_stop_at_the_first_failure()
    {
        Gen.Int.Select(Gen.Int).Sample((first, second) =>
        {
            var combined = from left in Parse(first)
                           from right in Parse(second)
                           select (long)left + right;
            var firstFailure = first < 0 ? $"negative {first}" : null;
            var failure = firstFailure ?? (second < 0 ? $"negative {second}" : null);
            Result<long, string> expected = failure is null ? Result.Succeeded((long)first + second) : Result.Failed(failure);
            return combined == expected;
        });
    }

    /// <summary>Sequence の全ての成功の保持と、最初の失敗での停止</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Sequence))]
    public void Sequence_keeps_every_success_or_returns_the_first_failure()
    {
        Gen.Int[-3, 3].Array[0, 6].Sample(values =>
        {
            var sequenced = values.Select(Parse).Sequence();
            var firstNegative = values.FirstOrDefault(value => value < 0, 0);
            return values.All(value => value >= 0)
                ? sequenced.Value is Succeeded<IReadOnlyList<int>> { Value: var kept } && kept.SequenceEqual(values)
                : sequenced.Value is Failed<string> { Failure: var failure } && failure == $"negative {firstNegative}";
        });
    }

    /// <summary>Traverse と Sequence は要素を Sequence と同じく束ね、最初の失敗の後の要素を評価しない</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Sequence))]
    public void Traverse_and_Sequence_do_not_evaluate_after_the_first_failure()
    {
        Gen.Int[-3, 3].Array[0, 6].Sample(values =>
        {
            var traversedVisits = new List<int>();
            var sequencedVisits = new List<int>();
            var traversed = values.Traverse(value => { traversedVisits.Add(value); return Parse(value); });
            var sequenced = values.Select(value => { sequencedVisits.Add(value); return Parse(value); }).Sequence();
            var failedAt = Array.FindIndex(values, value => value < 0);
            var expectedVisits = failedAt < 0 ? values : values.Take(failedAt + 1);
            return traversedVisits.SequenceEqual(expectedVisits) &&
                   sequencedVisits.SequenceEqual(expectedVisits) &&
                   traversed.Match(
                       kept => sequenced.Exists(other => other.SequenceEqual(kept)),
                       failure => sequenced.ExistsFailure(other => other == failure));
        });
    }

    /// <summary>Accumulate による全ての失敗の収集</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Accumulate))]
    public void Accumulate_collects_every_failure_in_order()
    {
        Gen.Int[-3, 3].Array[0, 6].Sample(values =>
        {
            var accumulated = values.Select(Parse).Accumulate();
            var failures = values.Where(value => value < 0).Select(value => $"negative {value}").ToArray();
            return failures.Length == 0
                ? accumulated.Value is Succeeded<IReadOnlyList<int>> { Value: var kept } && kept.SequenceEqual(values)
                : accumulated.Value is Failed<NonEmptyList<string>> { Failure: var collected } && collected.SequenceEqual(failures);
        });
    }

    /// <summary>Zip の成功値の組合せと、両方の失敗の収集</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Accumulate))]
    public void Zip_combines_successes_and_collects_both_failures()
    {
        Gen.Int[-3, 3].Select(Gen.Int[-3, 3]).Sample((first, second) =>
        {
            var zipped = Parse(first).Zip(Parse(second), (left, right) => left * right);
            var failures = new[] { first, second }.Where(value => value < 0).Select(value => $"negative {value}").ToArray();
            return failures.Length == 0
                ? zipped == Result.Succeeded(first * second)
                : zipped.Value is Failed<NonEmptyList<string>> { Failure: var collected } && collected.SequenceEqual(failures);
        });
    }

    /// <summary>selector の Accumulate による全ての要素の評価と、起きた順の全ての失敗の収集</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Accumulate))]
    public void Accumulate_with_a_selector_evaluates_every_element_and_collects_every_failure_in_order()
    {
        Gen.Int[-3, 3].Array[0, 6].Sample(values =>
        {
            var visits = new List<int>();
            var accumulated = values.Accumulate(value => { visits.Add(value); return Parse(value); });
            var failures = values.Where(value => value < 0).Select(value => $"negative {value}").ToArray();
            return visits.SequenceEqual(values) &&
                   (failures.Length == 0
                       ? accumulated.Value is Succeeded<IReadOnlyList<int>> { Value: var kept } && kept.SequenceEqual(values)
                       : accumulated.Value is Failed<NonEmptyList<string>> { Failure: var collected } && collected.SequenceEqual(failures));
        });
    }

    /// <summary>三つから八つの Zip の成功値の組合せと、引数の順の全ての失敗の収集</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Accumulate))]
    public void Zip_of_three_to_eight_results_collects_every_failure_in_argument_order()
    {
        Gen.Int[-3, 3].Array[8].Sample(values =>
        {
            var r = values.Select(Parse).ToArray();
            Result<int, NonEmptyList<string>>[] zipped =
            [
                r[0].Zip(r[1], r[2], (a, b, c) => a + b + c),
                r[0].Zip(r[1], r[2], r[3], (a, b, c, d) => a + b + c + d),
                r[0].Zip(r[1], r[2], r[3], r[4], (a, b, c, d, e) => a + b + c + d + e),
                r[0].Zip(r[1], r[2], r[3], r[4], r[5], (a, b, c, d, e, f) => a + b + c + d + e + f),
                r[0].Zip(r[1], r[2], r[3], r[4], r[5], r[6], (a, b, c, d, e, f, g) => a + b + c + d + e + f + g),
                r[0].Zip(r[1], r[2], r[3], r[4], r[5], r[6], r[7], (a, b, c, d, e, f, g, h) => a + b + c + d + e + f + g + h),
            ];
            return zipped.Select((result, index) => CombinesOrCollects(result, values.Take(index + 3).ToArray())).All(holds => holds);
        });
    }

    /// <summary>Sequence、Traverse、Accumulate、TraverseAsync が返す成功値の並びは、書き換えられる collection の型へ cast しても書き換えられない</summary>
    /// <returns>確認の完了</returns>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Sequence))]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Accumulate))]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Async))]
    public async Task Collected_successes_cannot_be_written_through_a_cast()
    {
        int[] values = [1, 2, 3];
        IReadOnlyList<int>[] collected =
        [
            Successes(values.Select(Parse).Sequence()),
            Successes(values.Traverse(Parse)),
            Successes(values.Select(Parse).Accumulate()),
            Successes(values.Accumulate(Parse)),
            Successes(await values.TraverseAsync(value => AsyncSamples.Task(Parse(value)))),
            Successes(await values.TraverseAsync(value => AsyncSamples.Value(Parse(value)))),
        ];
        foreach (var items in collected)
        {
            _ = ReadOnlyView.RejectsWrites(items);
            if (!items.SequenceEqual(values))
                throw new InvalidOperationException("束ねた成功値の並びが書き換えられた。");
        }
    }

    private static IReadOnlyList<int> Successes<TFailure>(Result<IReadOnlyList<int>, TFailure> result) =>
        result.IsFailed(out _, out var items) ? throw new InvalidOperationException("成功だけの並びの束ねが失敗を返した。") : items;

    private static bool CombinesOrCollects(Result<int, NonEmptyList<string>> result, int[] values)
    {
        var failures = values.Where(value => value < 0).Select(value => $"negative {value}").ToArray();
        return failures.Length == 0
            ? result == Result.Succeeded(values.Sum())
            : result.Value is Failed<NonEmptyList<string>> { Failure: var collected } && collected.SequenceEqual(failures);
    }
}
