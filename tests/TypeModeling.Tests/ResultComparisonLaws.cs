using CsCheck;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Domain;
using TypeModeling.Specification;

namespace TypeModeling.Tests;

/// <summary>Result の全順序の property 検証</summary>
public sealed class ResultComparisonLaws
{
    private static readonly Gen<(Result<int, int> Left, Result<int, int> Right)> Pairs = Gen.Select(
        Gen.Bool,
        Gen.Int[-3, 3],
        Gen.Bool,
        Gen.Int[-3, 3],
        (leftSucceeded, left, rightSucceeded, right) =>
            (Make(leftSucceeded, left), Make(rightSucceeded, right))
    );

    private static Result<int, int> Make(bool succeeded, int value) =>
        succeeded ? Result.Succeeded(value) : Result.Failed(value);

    /// <summary>Succeeded の Failed より前への配置
    /// 同じ case どうしの値の順序での比較
    /// 演算子と CompareTo の一致</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Ordering))]
    public void Succeeded_precedes_Failed_and_same_cases_are_ordered_by_value()
    {
        Pairs.Sample(
            (left, right) =>
            {
                var leftFailed = left.IsFailed(out var leftFailure, out var leftValue);
                var rightFailed = right.IsFailed(out var rightFailure, out var rightValue);
                var expected = (leftFailed, rightFailed) switch
                {
                    (false, false) => Math.Sign(leftValue.CompareTo(rightValue)),
                    (true, true) => Math.Sign(leftFailure.Failure.CompareTo(rightFailure.Failure)),
                    (false, true) => -1,
                    (true, false) => 1,
                };
                var compared = Math.Sign(left.CompareTo(right));
                return compared == expected
                    && Math.Sign(((IComparable)left).CompareTo(right)) == expected
                    && (left < right) == (compared < 0)
                    && (left <= right) == (compared <= 0)
                    && (left > right) == (compared > 0)
                    && (left >= right) == (compared >= 0);
            }
        );
    }

    /// <summary>成功を値の昇順に並べてから失敗を値の昇順に並べる並べ替え</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Ordering))]
    public void Sorting_places_successes_before_failures_in_ascending_order()
    {
        Gen.Int[-9, 9]
            .Array[0, 8]
            .Sample(values =>
            {
                var results = values.Select(value => Make(value >= 0, Math.Abs(value))).ToArray();
                var sorted = results.OrderBy(result => result).ToArray();
                var expected = values
                    .Where(value => value >= 0)
                    .OrderBy(value => value)
                    .Select(value => Make(true, value))
                    .Concat(
                        values
                            .Where(value => value < 0)
                            .Select(Math.Abs)
                            .OrderBy(value => value)
                            .Select(value => Make(false, value))
                    );
                return sorted.SequenceEqual(expected);
            });
    }

    /// <summary>比較できない値どうしの比較の ArgumentException
    /// 未初期化の Result の比較の InvalidOperationException</summary>
    /// <returns>確認の完了</returns>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Ordering))]
    public async Task Comparing_incomparable_values_or_uninitialized_results_throws()
    {
        IComparable left = (Result<object, string>)Result.Succeeded(new object());
        Result<object, string> right = Result.Succeeded(new object());
        await Assert.That(() => left.CompareTo(right)).Throws<ArgumentException>();
        await Assert.That(() => left.CompareTo("other")).Throws<ArgumentException>();
        await Assert.That(left.CompareTo(null) > 0).IsTrue();
        var uninitialized = new Result<int, int>[1].Single();
        _ = Expect.Throws<InvalidOperationException>(() => uninitialized.CompareTo(Make(true, 1)));
        _ = Expect.Throws<InvalidOperationException>(() => Make(true, 1).CompareTo(uninitialized));
    }

    /// <summary>未初期化の Result を含む比較の相手が null や Result 以外でもどの経路でも起きる InvalidOperationException</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Ordering))]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.DefaultState))]
    public void Every_comparison_path_rejects_an_uninitialized_result()
    {
        var uninitialized = new Result<int, int>[1].Single();
        _ = Expect.Throws<InvalidOperationException>(() => uninitialized.CompareTo(null));
        _ = Expect.Throws<InvalidOperationException>(() => uninitialized.CompareTo("other"));
        _ = Expect.Throws<InvalidOperationException>(() =>
            Comparer<Result<int, int>>.Default.Compare(uninitialized, uninitialized)
        );
        _ = Expect.Throws<InvalidOperationException>(() =>
            new[] { Make(true, 1), uninitialized }.OrderBy(result => result).ToArray()
        );
        Result<int, int>[] others = [uninitialized, Make(true, 1), Make(false, 1)];
        foreach (var other in others)
        {
            _ = Expect.Throws<InvalidOperationException>(() =>
                uninitialized.CompareTo((object)other)
            );
            _ = Expect.Throws<InvalidOperationException>(() =>
                other.CompareTo((object)uninitialized)
            );
            _ = Expect.Throws<InvalidOperationException>(() =>
                Comparer<Result<int, int>>.Default.Compare(other, uninitialized)
            );
            _ = Expect.Throws<InvalidOperationException>(() => uninitialized < other);
            _ = Expect.Throws<InvalidOperationException>(() => other <= uninitialized);
            _ = Expect.Throws<InvalidOperationException>(() => uninitialized > other);
            _ = Expect.Throws<InvalidOperationException>(() => other >= uninitialized);
        }
    }
}
