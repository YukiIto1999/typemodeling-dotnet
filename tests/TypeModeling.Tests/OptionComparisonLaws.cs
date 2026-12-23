using CsCheck;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Domain;
using TypeModeling.Specification;

namespace TypeModeling.Tests;

/// <summary>Option の等価と全順序の property 検証</summary>
public sealed class OptionComparisonLaws
{
    private static readonly Gen<(Option<int> Left, Option<int> Right)> Pairs = Gen.Select(
        Gen.Bool,
        Gen.Int[-3, 3],
        Gen.Bool,
        Gen.Int[-3, 3],
        (leftSome, left, rightSome, right) => (Make(leftSome, left), Make(rightSome, right))
    );

    private static Option<int> Make(bool some, int value) =>
        some ? Option.Some(value) : Option.None;

    /// <summary>ともに None かともに Some で値が等しいときだけの等価</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Equality))]
    public void Options_are_equal_exactly_when_both_are_None_or_both_hold_equal_values()
    {
        Pairs.Sample(
            (left, right) =>
            {
                var leftNone = left.IsNone(out var leftValue);
                var rightNone = right.IsNone(out var rightValue);
                var expected = leftNone == rightNone && (leftNone || leftValue == rightValue);
                return left.Equals(right) == expected
                    && left.Equals((object)right) == expected
                    && (left == right) == expected
                    && (left != right) == !expected
                    && (!expected || left.GetHashCode() == right.GetHashCode());
            }
        );
    }

    /// <summary>None の Some より前への配置
    /// Some どうしの値の順序での比較
    /// 演算子と CompareTo の一致</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Ordering))]
    public void None_precedes_Some_and_Some_values_are_ordered_by_value()
    {
        Pairs.Sample(
            (left, right) =>
            {
                var leftNone = left.IsNone(out var leftValue);
                var rightNone = right.IsNone(out var rightValue);
                var expected = (leftNone, rightNone) switch
                {
                    (true, true) => 0,
                    (true, false) => -1,
                    (false, true) => 1,
                    _ => Math.Sign(leftValue.CompareTo(rightValue)),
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

    /// <summary>None を先頭に Some を値の昇順に並べる並べ替え</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Ordering))]
    public void Sorting_places_None_first_and_Some_in_ascending_order()
    {
        Gen.Int[-9, 9]
            .Array[0, 8]
            .Sample(values =>
            {
                var options = values
                    .Select(value => value < 0 ? OptionSamples.None : Option.Some(value))
                    .ToArray();
                var sorted = options.OrderBy(option => option).ToArray();
                var expected = values
                    .Where(value => value < 0)
                    .Select(_ => OptionSamples.None)
                    .Concat(
                        values
                            .Where(value => value >= 0)
                            .OrderBy(value => value)
                            .Select(value => (Option<int>)Option.Some(value))
                    );
                return sorted.SequenceEqual(expected);
            });
    }

    /// <summary>比較できない値どうしの比較の ArgumentException</summary>
    /// <returns>確認の完了</returns>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Ordering))]
    public async Task Comparing_incomparable_values_throws_ArgumentException()
    {
        IComparable left = (Option<object>)Option.Some(new object());
        Option<object> right = Option.Some(new object());
        await Assert.That(() => left.CompareTo(right)).Throws<ArgumentException>();
        await Assert.That(() => left.CompareTo("other")).Throws<ArgumentException>();
        await Assert.That(left.CompareTo(null) > 0).IsTrue();
    }

    /// <summary>default の Option の None としての比較と null より後で Some より前の配置</summary>
    /// <returns>確認の完了</returns>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Ordering))]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.DefaultState))]
    public async Task A_default_option_compares_as_None()
    {
        var unset = new Option<int>[1].Single();
        await Assert.That(unset.CompareTo(null) > 0).IsTrue();
        await Assert
            .That(
                unset.CompareTo((object)(Option<int>)Option.None) == 0
                    && unset.CompareTo(Option.Some(0)) < 0
            )
            .IsTrue();
        await Assert
            .That(
                unset == Option.None
                    && unset.GetHashCode() == ((Option<int>)Option.None).GetHashCode()
            )
            .IsTrue();
    }
}
