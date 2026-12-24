using CsCheck;
using TUnit.Core;
using TypeModeling.Specification;
using TypeModeling.Tests.Samples;
using TypeModeling.Tests.Support;

namespace TypeModeling.Tests;

/// <summary>値オブジェクトが基底値で等価になることの property 検証</summary>
[Verifies(typeof(ValueObjectCapabilities), nameof(ValueObjectCapabilities.Equality))]
public sealed class ValueObjectEqualityLaws
{
    private static readonly Gen<string> Labels = Gen.Int[0, 3].Select(index => "label" + index);

    /// <summary>class の値の基底値が等しいときの等価と hash と == と != の Equals との一致</summary>
    [Test]
    public void Class_values_are_equal_exactly_when_their_underlying_values_are_equal()
    {
        Gen.Select(Labels, Labels)
            .Sample(
                (leftRaw, rightRaw) =>
                {
                    var left = Parsed.Value(SampleLabel.Parse(leftRaw));
                    var right = Parsed.Value(SampleLabel.Parse(rightRaw));
                    var expected = leftRaw == rightRaw;
                    return left.Equals(right) == expected
                        && left.Equals((object)right) == expected
                        && (left == right) == expected
                        && (left != right) != expected
                        && (!expected || left.GetHashCode() == right.GetHashCode());
                }
            );
    }

    /// <summary>struct の値の基底値が等しいときの等価と hash と == と != の Equals との一致</summary>
    [Test]
    public void Struct_values_are_equal_exactly_when_their_underlying_values_are_equal()
    {
        Gen.Select(Gen.Int[-3, 3], Gen.Int[-3, 3])
            .Sample(
                (leftRaw, rightRaw) =>
                {
                    var left = Parsed.Value(SampleLevel.Parse(leftRaw));
                    var right = Parsed.Value(SampleLevel.Parse(rightRaw));
                    var expected = leftRaw == rightRaw;
                    return left.Equals(right) == expected
                        && left.Equals((object)right) == expected
                        && (left == right) == expected
                        && (left != right) != expected
                        && (!expected || left.GetHashCode() == right.GetHashCode());
                }
            );
    }

    /// <summary>class の値の null とも基底値が同じ別の型の値とも等しくないこと</summary>
    [Test]
    public void A_class_value_equals_neither_null_nor_its_raw_underlying_value()
    {
        Labels.Sample(raw =>
        {
            var label = Parsed.Value(SampleLabel.Parse(raw));
            SampleLabel? missing = null;
            return !label.Equals(missing)
                && !label.Equals((object?)null)
                && !label.Equals((object)raw)
                && label != missing
                && missing != label
                && (missing == null);
        });
    }
}
