using CsCheck;
using TUnit.Core;
using TypeModeling.Specification;
using TypeModeling.Tests.Samples;
using TypeModeling.Tests.Support;

namespace TypeModeling.Tests;

/// <summary>[Comparable] の値オブジェクトが基底値の順序で並ぶことの property 検証</summary>
[Verifies(typeof(ValueObjectCapabilities), nameof(ValueObjectCapabilities.Ordering))]
public sealed class ValueObjectOrderingLaws
{
    private static readonly Gen<string> Labels = Gen.OneOfConst("a", "b", "B", "ab", "Z", "é");

    /// <summary>class の値の基底値の序数の順序での並び
    /// 順序と等価の一致
    /// 比較の演算子と CompareTo の一致</summary>
    [Test]
    public void Class_values_are_ordered_ordinally_by_their_underlying_values()
    {
        Gen.Select(Labels, Labels)
            .Sample(
                (leftRaw, rightRaw) =>
                {
                    var left = Parsed.Value(SampleLabel.Parse(leftRaw));
                    var right = Parsed.Value(SampleLabel.Parse(rightRaw));
                    var expected = Math.Sign(string.CompareOrdinal(leftRaw, rightRaw));
                    var compared = Math.Sign(left.CompareTo(right));
                    return compared == expected
                        && Math.Sign(((IComparable)left).CompareTo(right)) == expected
                        && (compared == 0) == left.Equals(right)
                        && (left < right) == (compared < 0)
                        && (left <= right) == (compared <= 0)
                        && (left > right) == (compared > 0)
                        && (left >= right) == (compared >= 0);
                }
            );
    }

    /// <summary>struct の値の基底値の順序での並びと Parse を経ない default の値の他の値より前の並び</summary>
    [Test]
    public void Struct_values_are_ordered_by_their_underlying_values_after_the_default_value()
    {
        Gen.Int[-3, 3]
            .Array[0, 6]
            .Sample(values =>
            {
                var blank = new SampleLevel[1].Single();
                var levels = values
                    .Select(value => Parsed.Value(SampleLevel.Parse(value)))
                    .Append(blank)
                    .ToArray();
                var sorted = levels.Order().ToArray();
                return sorted[0] == blank
                    && sorted.Skip(1).Select(level => level.Value).SequenceEqual(values.Order())
                    && sorted
                        .Skip(1)
                        .All(level => blank < level && level > blank && blank.CompareTo(level) < 0);
            });
    }

    /// <summary>複数 field の値の Parse の引数の順の辞書式の順序での並びと順序と等価の一致</summary>
    [Test]
    public void Multi_field_values_are_ordered_lexicographically_by_their_fields()
    {
        var bounds = Gen.Int[-2, 2].SelectMany(low => Gen.Int[low, 3].Select(high => (low, high)));
        Gen.Select(bounds, bounds)
            .Sample(
                (left, right) =>
                {
                    var leftRange = Parsed.Value(SampleRange.Parse(left.low, left.high));
                    var rightRange = Parsed.Value(SampleRange.Parse(right.low, right.high));
                    var expected = Math.Sign(left.CompareTo(right));
                    var compared = Math.Sign(leftRange.CompareTo(rightRange));
                    return compared == expected
                        && (compared == 0) == leftRange.Equals(rightRange)
                        && (leftRange < rightRange) == (compared < 0)
                        && (leftRange >= rightRange) == (compared >= 0);
                }
            );
    }

    /// <summary>class の null の他の値より前の並びと別の型との比較の ArgumentException</summary>
    [Test]
    public void A_null_class_value_orders_first_and_another_type_is_rejected()
    {
        var label = Parsed.Value(SampleLabel.Parse("a"));
        SampleLabel? missing = null;
        SampleLabel? alsoMissing = null;
        if (label.CompareTo(missing) <= 0 || ((IComparable)label).CompareTo(null) <= 0)
            throw new InvalidOperationException("null が値より前に並ばなかった");

        if (!(missing < label && missing <= label && label > missing && label >= missing))
            throw new InvalidOperationException("比較の演算子が null を値より前に置かなかった");

        if (!(missing <= alsoMissing && missing >= alsoMissing) || missing < alsoMissing)
            throw new InvalidOperationException("null どうしが同じ順位にならなかった");

        _ = Expect.Throws<ArgumentException>(() => ((IComparable)label).CompareTo("a"));
    }
}
