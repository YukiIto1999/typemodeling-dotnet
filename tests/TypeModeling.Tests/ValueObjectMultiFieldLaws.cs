using CsCheck;
using TUnit.Core;
using TypeModeling.Specification;
using TypeModeling.Tests.Samples;
using TypeModeling.Tests.Support;

namespace TypeModeling.Tests;

/// <summary>複数 field の値オブジェクトの検証
/// 値になる Parse を経た組み合わせだけ
/// field の読み取りと分解と構造の比較</summary>
[Verifies(typeof(ValueObjectCapabilities), nameof(ValueObjectCapabilities.MultiField))]
public sealed class ValueObjectMultiFieldLaws
{
    /// <summary>Parse が受け入れた組み合わせだけの値
    /// property と Deconstruct による Parse の引数の返却</summary>
    [Test]
    public void Parse_makes_a_value_only_from_an_accepted_combination_and_exposes_its_fields()
    {
        Gen.Select(Gen.Int[-5, 5], Gen.Int[-5, 5])
            .Sample(
                (low, high) =>
                {
                    var parsed = SampleRange.Parse(low, high);
                    if (low > high)
                        return parsed.IsFailed(out var failed, out _)
                            && failed.Failure == "inverted";

                    if (parsed.IsFailed(out _, out var range))
                        return false;

                    var (readLow, readHigh) = range;
                    return range.Low == low
                        && range.High == high
                        && readLow == low
                        && readHigh == high
                        && range.ToString()
                            == string.Create(
                                System.Globalization.CultureInfo.CurrentCulture,
                                $"SampleRange {{ Low = {low}, High = {high} }}"
                            );
                }
            );
    }

    /// <summary>class の値の全ての field が等しいときの等価と hash と == と != の Equals との一致</summary>
    [Test]
    public void Class_values_are_equal_exactly_when_all_fields_are_equal()
    {
        var bounds = Gen.Select(Gen.Int[0, 2], Gen.Int[2, 4]);
        Gen.Select(bounds, bounds)
            .Sample(
                (left, right) =>
                {
                    var leftRange = Parsed.Value(SampleRange.Parse(left.Item1, left.Item2));
                    var rightRange = Parsed.Value(SampleRange.Parse(right.Item1, right.Item2));
                    var expected = left == right;
                    return leftRange.Equals(rightRange) == expected
                        && leftRange.Equals((object)rightRange) == expected
                        && (leftRange == rightRange) == expected
                        && (leftRange != rightRange) != expected
                        && (!expected || leftRange.GetHashCode() == rightRange.GetHashCode());
                }
            );
    }

    /// <summary>struct の値の全ての field が等しいときの等価と null を受け取る field の null の比較</summary>
    [Test]
    public void Struct_values_are_equal_exactly_when_all_fields_are_equal()
    {
        var entries = Gen.Select(Gen.OneOfConst("a", "b"), Gen.OneOfConst<int?>(null, 1, 2));
        Gen.Select(entries, entries)
            .Sample(
                (left, right) =>
                {
                    var leftEntry = Parsed.Value(SampleEntry.Parse(left.Item1, left.Item2));
                    var rightEntry = Parsed.Value(SampleEntry.Parse(right.Item1, right.Item2));
                    var expected = left == right;
                    return leftEntry.Equals(rightEntry) == expected
                        && (leftEntry == rightEntry) == expected
                        && (leftEntry != rightEntry) != expected
                        && (!expected || leftEntry.GetHashCode() == rightEntry.GetHashCode());
                }
            );
    }

    /// <summary>struct の default の値の property と Deconstruct での InvalidOperationException
    /// Parse を経たどの値とも等しくないこと</summary>
    [Test]
    public void A_default_struct_has_no_fields_and_equals_no_parsed_value()
    {
        Gen.Int[0, 9]
            .Sample(rank =>
            {
                var blank = new SampleEntry[1].Single();
                var parsed = Parsed.Value(SampleEntry.Parse("entry", rank));
                _ = Expect.Throws<InvalidOperationException>(() => blank.Name);
                _ = Expect.Throws<InvalidOperationException>(() => blank.Rank!);
                _ = Expect.Throws<InvalidOperationException>(() =>
                {
                    var (name, _) = blank;
                    return name;
                });
                return blank != parsed
                    && blank == new SampleEntry[1].Single()
                    && blank.GetHashCode()
                        == new SampleEntry[1]
                            .Single()
                            .GetHashCode()
                    && blank.ToString().Length == 0
                    && parsed.ToString()
                        == string.Create(
                            System.Globalization.CultureInfo.CurrentCulture,
                            $"SampleEntry {{ Name = entry, Rank = {rank} }}"
                        );
            });
    }
}
