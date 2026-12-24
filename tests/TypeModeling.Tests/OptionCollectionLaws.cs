using CsCheck;
using TUnit.Core;
using TypeModeling.Domain;
using TypeModeling.Specification;

namespace TypeModeling.Tests;

/// <summary>Option の並びの束ね・組み合わせ・列としての扱いの property 検証</summary>
public sealed class OptionCollectionLaws
{
    private static Option<int> Parse(int value) => value < 0 ? Option.None : Option.Some(value);

    /// <summary>Sequence の全て Some のときの値の並びの返却
    /// そうでないときの None の返却
    /// 最初の None の後の評価の省略</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Sequence))]
    public void Sequence_collects_all_values_and_stops_at_the_first_None()
    {
        Gen.Int[-3, 9]
            .Array[0, 6]
            .Sample(values =>
            {
                var evaluated = 0;
                var sequenced = values
                    .Select(value =>
                    {
                        evaluated++;
                        return Parse(value);
                    })
                    .Sequence();
                var firstNone = Array.FindIndex(values, value => value < 0);
                var expectedEvaluated = firstNone < 0 ? values.Length : firstNone + 1;
                var matches =
                    firstNone < 0
                        ? !sequenced.IsNone(out var collected) && collected.SequenceEqual(values)
                        : sequenced.IsNone(out _);
                return matches && evaluated == expectedEvaluated;
            });
    }

    /// <summary>Traverse の要素を Option に写してからの Sequence と同じ束ね
    /// 束ねた後の Map で求まる和</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Sequence))]
    public void Traverse_equals_Select_then_Sequence()
    {
        Gen.Int[-3, 9]
            .Array[0, 6]
            .Sample(values =>
            {
                var traversed = values.Traverse(Parse);
                var sequenced = values.Select(Parse).Sequence();
                return traversed.Map(items => items.Sum()) == sequenced.Map(items => items.Sum())
                    && traversed.IsNone(out _) == sequenced.IsNone(out _);
            });
    }

    /// <summary>Sequence と Traverse が返す値の並びの書き換えられる collection の型への cast での書き換えの拒否</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Sequence))]
    public void Collected_values_cannot_be_written_through_a_cast()
    {
        int[] values = [1, 2, 3];
        Option<IReadOnlyList<int>>[] collected =
        [
            values.Select(Parse).Sequence(),
            values.Traverse(Parse),
        ];
        foreach (var option in collected)
        {
            if (option.IsNone(out var items))
                throw new InvalidOperationException("Some だけの並びの束ねが None を返した。");

            _ = ReadOnlyView.RejectsWrites(items);
            if (!items.SequenceEqual(values))
                throw new InvalidOperationException("束ねた値の並びが書き換えられた。");
        }
    }

    /// <summary>Zip の両方が Some のときだけの値の組か組み合わせた値の返却</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Zip))]
    public void Zip_pairs_values_only_when_both_are_Some()
    {
        OptionSamples
            .Options.Select(OptionSamples.Options)
            .Sample(
                (option, other) =>
                {
                    var optionNone = option.IsNone(out var value);
                    var otherNone = other.IsNone(out var otherValue);
                    var both = !optionNone && !otherNone;
                    var pair = both
                        ? Option.Some((value, otherValue))
                        : (Option<(int, int)>)Option.None;
                    return option.Zip(other) == pair
                        && option.Zip(other, (left, right) => left - right)
                            == pair.Map(tuple => tuple.Item1 - tuple.Item2);
                }
            );
    }

    /// <summary>多引数の Zip の全てが Some のときだけの Some の返却</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Zip))]
    public void Zip_of_many_options_is_Some_only_when_all_are_Some()
    {
        Gen.Int[-1, 5]
            .Array[8]
            .Sample(values =>
            {
                var o = values.Select(Parse).ToArray();
                var allSome = values.All(value => value >= 0);
                var three = o[0].Zip(o[1], o[2]);
                var eight = o[0]
                    .Zip(o[1], o[2], o[3], o[4], o[5], o[6], o[7], (a, b, c, d, e, f, g, h) =>
                        a + b + c + d + e + f + g + h
                    );
                return three.IsNone(out _) == !values.Take(3).All(value => value >= 0)
                    && (three.IsNone(out var triple) || triple == (values[0], values[1], values[2]))
                    && eight == (allSome ? Option.Some(values.Sum()) : OptionSamples.None);
            });
    }

    /// <summary>Unzip による組の Option の Option の組への分割</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Zip))]
    public void Unzip_splits_a_pair_option_into_a_pair_of_options()
    {
        OptionSamples
            .Options.Select(OptionSamples.Options)
            .Sample(
                (option, other) =>
                {
                    var both = option.Zip(other);
                    var (first, second) = both.Unzip();
                    return both.IsNone(out _)
                        ? first == OptionSamples.None && second == OptionSamples.None
                        : first == option && second == other;
                }
            );
    }

    /// <summary>Reduce の両方が Some のときの組み合わせと一方だけが Some のときのその Some の返却</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Zip))]
    public void Reduce_combines_both_values_or_keeps_the_only_Some()
    {
        OptionSamples
            .Options.Select(OptionSamples.Options)
            .Sample(
                (option, other) =>
                {
                    var expected = (
                        option.IsNone(out var value),
                        other.IsNone(out var otherValue)
                    ) switch
                    {
                        (false, false) => Option.Some(value + otherValue),
                        (false, true) => option,
                        (true, false) => other,
                        _ => OptionSamples.None,
                    };
                    return option.Reduce(other, (left, right) => left + right) == expected;
                }
            );
    }

    /// <summary>ToEnumerable の Some のときの値だけの列と None のときの空の列</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.ToEnumerable))]
    public void ToEnumerable_yields_the_value_of_Some_and_nothing_for_None()
    {
        OptionSamples.Options.Sample(option =>
            option.ToEnumerable().SequenceEqual(option.IsNone(out var value) ? [] : new[] { value })
            && option.ToEnumerable().Count() == (option.IsNone(out _) ? 0 : 1)
        );
    }
}
