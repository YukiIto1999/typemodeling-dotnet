using CsCheck;
using TUnit.Core;
using TypeModeling.Domain;
using TypeModeling.Specification;

namespace TypeModeling.Tests;

/// <summary>Option の代わりの選択・取り出し・畳み込み・問い・絞り込みの property 検証</summary>
public sealed class OptionCombinatorLaws
{
    private static readonly Gen<(Option<int> Option, Option<int> Other)> Pairs =
        OptionSamples.Options.Select(OptionSamples.Options);

    /// <summary>Or と OrElse の Some の素通しと None のときの代わりの Option の返却</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.OrElse))]
    public void Or_and_OrElse_keep_Some_and_replace_None()
    {
        Pairs.Sample(
            (option, alternative) =>
            {
                var calls = 0;
                var orElse = option.OrElse(() =>
                {
                    calls++;
                    return alternative;
                });
                var expected = option.IsNone(out _) ? alternative : option;
                return option.Or(alternative) == expected
                    && orElse == expected
                    && calls == (option.IsNone(out _) ? 1 : 0);
            }
        );
    }

    /// <summary>Xor のちょうど一方が Some のときだけのその Some の返却</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.OrElse))]
    public void Xor_returns_the_only_Some()
    {
        Pairs.Sample(
            (option, other) =>
            {
                var expected = (option.IsNone(out _), other.IsNone(out _)) switch
                {
                    (false, true) => option,
                    (true, false) => other,
                    _ => OptionSamples.None,
                };
                return option.Xor(other) == expected;
            }
        );
    }

    /// <summary>ValueOr の Some のときの値と None のときの代わりの値の返却
    /// None のときだけの関数の呼び出し</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.ValueOr))]
    public void ValueOr_returns_the_value_or_the_fallback()
    {
        OptionSamples
            .Options.Select(Gen.Int)
            .Sample(
                (option, fallback) =>
                {
                    var calls = 0;
                    var lazy = option.ValueOr(() =>
                    {
                        calls++;
                        return fallback;
                    });
                    var expected = option.IsNone(out var value) ? fallback : value;
                    return option.ValueOr(fallback) == expected
                        && lazy == expected
                        && calls == (option.IsNone(out _) ? 1 : 0);
                }
            );
    }

    /// <summary>Match の Some の値への関数の結果か None のときの値の返却</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Match))]
    public void Match_folds_each_case()
    {
        OptionSamples
            .Options.Select(Gen.Int[-9, 9])
            .Sample(
                (option, state) =>
                {
                    var expected = option.IsNone(out var value) ? state : state + value;
                    return option.Match(item => state + item, () => state) == expected
                        && option.Match(item => state + item, state) == expected;
                }
            );
    }

    /// <summary>Tap の Some の値にだけの動作の適用と元の Option の返却</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Tap))]
    public void Tap_runs_the_action_on_Some_and_returns_the_option()
    {
        OptionSamples.Options.Sample(option =>
        {
            var seen = new List<int>();
            var returned = option.Tap(seen.Add);
            var expected = option.IsNone(out var value) ? [] : new[] { value };
            return returned == option && seen.SequenceEqual(expected);
        });
    }

    /// <summary>Exists・ForAll・Contains の Some の値についての問いへの答え</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Predicates))]
    public void Predicates_answer_questions_about_the_value()
    {
        OptionSamples
            .Options.Select(Gen.Int[-50, 50])
            .Sample(
                (option, probe) =>
                {
                    static bool Positive(int item) => item > 0;
                    var none = option.IsNone(out var value);
                    return option.Exists(Positive) == (!none && Positive(value))
                        && option.ForAll(Positive) == (none || Positive(value))
                        && option.Contains(probe) == (!none && value == probe);
                }
            );
    }

    /// <summary>Filter と where による条件を満たす Some だけの保持</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Filter))]
    public void Filter_keeps_only_the_Some_that_satisfies_the_predicate()
    {
        OptionSamples.Options.Sample(option =>
        {
            static bool Even(int item) => item % 2 == 0;
            var query = from value in option where Even(value) select value;
            var expected = !option.IsNone(out var held) && Even(held) ? option : OptionSamples.None;
            return option.Filter(Even) == expected && query == expected;
        });
    }
}
