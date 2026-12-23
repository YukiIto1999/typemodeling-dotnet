using CsCheck;
using TypeModeling.Specification;
using TypeModeling.Tests.Samples;
using TypeModeling.Tests.Support;
using TUnit.Core;

namespace TypeModeling.Tests;

/// <summary>struct の値オブジェクトが Parse を経た値と経ない default の値を区別することの検証</summary>
[Verifies(typeof(ValueObjectCapabilities), nameof(ValueObjectCapabilities.Struct))]
public sealed class ValueObjectStructLaws
{
    /// <summary>Parse を経た値は基底値を持ち、Parse が拒む値は値にならない</summary>
    [Test]
    public void Parse_makes_a_value_only_from_an_accepted_underlying_value()
    {
        Gen.Int[-1_000, 1_000].Sample(raw =>
        {
            var parsed = SampleDistance.Parse(raw);
            return raw < 0
                ? parsed.IsFailed(out var failed, out _) && failed.Failure == "negative"
                : !parsed.IsFailed(out _, out var distance) && distance.Value == raw && distance.ToString() == raw.ToString(System.Globalization.CultureInfo.CurrentCulture);
        });
    }

    /// <summary>配列の要素の default の値は Value の読み出しで InvalidOperationException を投げ、Parse を経たどの値とも等しくない</summary>
    [Test]
    public void A_default_element_has_no_value_and_equals_no_parsed_value()
    {
        Gen.Int[0, 1_000].Sample(raw =>
        {
            var blank = new SampleDistance[1].Single();
            var parsed = Parsed.Value(SampleDistance.Parse(raw));
            _ = Expect.Throws<InvalidOperationException>(() => blank.Value);
            return blank != parsed &&
                   !blank.Equals(parsed) &&
                   blank == new SampleDistance[1].Single() &&
                   blank.GetHashCode() == new SampleDistance[1].Single().GetHashCode() &&
                   blank.ToString().Length == 0;
        });
    }
}
