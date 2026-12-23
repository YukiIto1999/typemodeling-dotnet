using CsCheck;
using TUnit.Core;
using TypeModeling.Specification;
using TypeModeling.Tests.Samples;
using TypeModeling.Tests.Support;

namespace TypeModeling.Tests;

/// <summary>struct の値オブジェクトが Parse を経た値と経ない default の値を区別することの検証</summary>
[Verifies(typeof(ValueObjectCapabilities), nameof(ValueObjectCapabilities.Struct))]
public sealed class ValueObjectStructLaws
{
    /// <summary>Parse を経た値の基底値の保持と Parse が拒む値の拒否</summary>
    [Test]
    public void Parse_makes_a_value_only_from_an_accepted_underlying_value()
    {
        Gen.Int[-1_000, 1_000]
            .Sample(raw =>
            {
                var parsed = SampleDistance.Parse(raw);
                return raw < 0
                    ? parsed.IsFailed(out var failed, out _) && failed.Failure == "negative"
                    : !parsed.IsFailed(out _, out var distance)
                        && distance.Value == raw
                        && distance.ToString()
                            == raw.ToString(System.Globalization.CultureInfo.CurrentCulture);
            });
    }

    /// <summary>配列の要素の default の値の Value の読み出しでの InvalidOperationException
    /// Parse を経たどの値とも等しくないこと</summary>
    [Test]
    public void A_default_element_has_no_value_and_equals_no_parsed_value()
    {
        Gen.Int[0, 1_000]
            .Sample(raw =>
            {
                var blank = new SampleDistance[1].Single();
                var parsed = Parsed.Value(SampleDistance.Parse(raw));
                _ = Expect.Throws<InvalidOperationException>(() => blank.Value);
                return blank != parsed
                    && !blank.Equals(parsed)
                    && blank == new SampleDistance[1].Single()
                    && blank.GetHashCode()
                        == new SampleDistance[1]
                            .Single()
                            .GetHashCode()
                    && blank.ToString().Length == 0;
            });
    }
}
