using CsCheck;
using TUnit.Core;
using TypeModeling.Specification;
using TypeModeling.Tests.Samples;
using TypeModeling.Tests.Support;

namespace TypeModeling.Tests;

/// <summary>[Quantity] の値オブジェクトの同じ単位の演算の property 検証</summary>
[Verifies(typeof(ValueObjectCapabilities), nameof(ValueObjectCapabilities.UnitOfMeasure))]
public sealed class ValueObjectQuantityLaws
{
    private static readonly Gen<int> Distances = Gen.Int[0, 10_000];

    private static readonly Gen<int> Factors = Gen.Int[1, 100];

    /// <summary>同じ単位の和と差・数との積と商・同じ単位どうしの商と基底値の演算の一致</summary>
    [Test]
    public void Operators_follow_the_arithmetic_of_the_underlying_values()
    {
        Gen.Select(Distances, Distances, Factors)
            .Sample(
                (leftRaw, rightRaw, factor) =>
                {
                    var left = Parsed.Value(SampleDistance.Parse(Math.Max(leftRaw, rightRaw)));
                    var right = Parsed.Value(SampleDistance.Parse(Math.Min(leftRaw, rightRaw)));
                    var divisor = Parsed.Value(SampleDistance.Parse(factor));
                    int ratio = left / divisor;
                    return (left + right).Value == left.Value + right.Value
                        && (left - right).Value == left.Value - right.Value
                        && (left * factor).Value == left.Value * factor
                        && (factor * left).Value == factor * left.Value
                        && (left / factor).Value == left.Value / factor
                        && ratio == left.Value / factor;
                }
            );
    }

    /// <summary>Parse を通らない結果の ArithmeticException と基底値の型を超える結果の OverflowException</summary>
    [Test]
    public void Results_outside_Parse_or_the_underlying_range_throw()
    {
        Gen.Select(Distances, Factors)
            .Sample(
                (raw, gap) =>
                {
                    var smaller = Parsed.Value(SampleDistance.Parse(raw));
                    var larger = Parsed.Value(SampleDistance.Parse(raw + gap));
                    var largest = Parsed.Value(SampleDistance.Parse(int.MaxValue));
                    var rejected = Expect.Throws<ArithmeticException>(() => smaller - larger);
                    _ = Expect.Throws<OverflowException>(() => largest + larger);
                    _ = Expect.Throws<OverflowException>(() => largest * (gap + 1));
                    return rejected.GetType() == typeof(ArithmeticException);
                }
            );
    }
}
