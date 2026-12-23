using CsCheck;
using TypeModeling.Domain;
using TypeModeling.Specification;
using TUnit.Core;

namespace TypeModeling.Tests;

/// <summary>Option の並びの束ね、組み合わせ、列としての扱いの property 検証</summary>
public sealed class OptionCollectionLaws
{
    private static Option<int> Parse(int value) => value < 0 ? Option.None : Option.Some(value);

    /// <summary>Sequence は全て Some なら値の並びを、そうでなければ None を返し、最初の None の後を評価しない</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Sequence))]
    public void Sequence_collects_all_values_and_stops_at_the_first_None()
    {
        Gen.Int[-3, 9].Array[0, 6].Sample(values =>
        {
            var evaluated = 0;
            var sequenced = values.Select(value => { evaluated++; return Parse(value); }).Sequence();
            var firstNone = Array.FindIndex(values, value => value < 0);
            var expectedEvaluated = firstNone < 0 ? values.Length : firstNone + 1;
            var matches = firstNone < 0
                ? !sequenced.IsNone(out var collected) && collected.SequenceEqual(values)
                : sequenced.IsNone(out _);
            return matches && evaluated == expectedEvaluated;
        });
    }

    /// <summary>Traverse は要素を Option に写してから Sequence と同じく束ね、和は束ねた後の Map で求まる</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Sequence))]
    public void Traverse_equals_Select_then_Sequence()
    {
        Gen.Int[-3, 9].Array[0, 6].Sample(values =>
        {
            var traversed = values.Traverse(Parse);
            var sequenced = values.Select(Parse).Sequence();
            return traversed.Map(items => items.Sum()) == sequenced.Map(items => items.Sum()) &&
                   traversed.IsNone(out _) == sequenced.IsNone(out _);
        });
    }

    /// <summary>Sequence、Traverse、TraverseAsync が返す値の並びは、書き換えられる collection の型へ cast しても書き換えられない</summary>
    /// <returns>確認の完了</returns>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Sequence))]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Async))]
    public async Task Collected_values_cannot_be_written_through_a_cast()
    {
        int[] values = [1, 2, 3];
        Option<IReadOnlyList<int>>[] collected =
        [
            values.Select(Parse).Sequence(),
            values.Traverse(Parse),
            await values.TraverseAsync(value => AsyncSamples.Task(Parse(value))),
            await values.TraverseAsync(value => AsyncSamples.Value(Parse(value))),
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

    /// <summary>Zip は両方が Some のときだけ値の組か組み合わせた値を返す</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Zip))]
    public void Zip_pairs_values_only_when_both_are_Some()
    {
        OptionSamples.Options.Select(OptionSamples.Options).Sample((option, other) =>
        {
            var optionNone = option.IsNone(out var value);
            var otherNone = other.IsNone(out var otherValue);
            var both = !optionNone && !otherNone;
            var pair = both ? Option.Some((value, otherValue)) : (Option<(int, int)>)Option.None;
            return option.Zip(other) == pair &&
                   option.Zip(other, (left, right) => left - right) == pair.Map(tuple => tuple.Item1 - tuple.Item2);
        });
    }

    /// <summary>多引数の Zip は全てが Some のときだけ Some を返す</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Zip))]
    public void Zip_of_many_options_is_Some_only_when_all_are_Some()
    {
        Gen.Int[-1, 5].Array[8].Sample(values =>
        {
            var o = values.Select(Parse).ToArray();
            var allSome = values.All(value => value >= 0);
            var three = o[0].Zip(o[1], o[2]);
            var eight = o[0].Zip(o[1], o[2], o[3], o[4], o[5], o[6], o[7], (a, b, c, d, e, f, g, h) => a + b + c + d + e + f + g + h);
            return three.IsNone(out _) == !values.Take(3).All(value => value >= 0) &&
                   (three.IsNone(out var triple) || triple == (values[0], values[1], values[2])) &&
                   eight == (allSome ? Option.Some(values.Sum()) : OptionSamples.None);
        });
    }

    /// <summary>Unzip は組の Option を Option の組に分ける</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Zip))]
    public void Unzip_splits_a_pair_option_into_a_pair_of_options()
    {
        OptionSamples.Options.Select(OptionSamples.Options).Sample((option, other) =>
        {
            var both = option.Zip(other);
            var (first, second) = both.Unzip();
            return both.IsNone(out _)
                ? first == OptionSamples.None && second == OptionSamples.None
                : first == option && second == other;
        });
    }

    /// <summary>Reduce は両方が Some なら組み合わせ、一方だけが Some ならその Some を返す</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Zip))]
    public void Reduce_combines_both_values_or_keeps_the_only_Some()
    {
        OptionSamples.Options.Select(OptionSamples.Options).Sample((option, other) =>
        {
            var expected = (option.IsNone(out var value), other.IsNone(out var otherValue)) switch
            {
                (false, false) => Option.Some(value + otherValue),
                (false, true) => option,
                (true, false) => other,
                _ => OptionSamples.None,
            };
            return option.Reduce(other, (left, right) => left + right) == expected;
        });
    }

    /// <summary>ToEnumerable は Some なら値だけを、None なら何も含まない列を返す</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.ToEnumerable))]
    public void ToEnumerable_yields_the_value_of_Some_and_nothing_for_None()
    {
        OptionSamples.Options.Sample(option =>
            option.ToEnumerable().SequenceEqual(option.IsNone(out var value) ? [] : new[] { value }) &&
            option.ToEnumerable().Count() == (option.IsNone(out _) ? 0 : 1));
    }
}
