using CsCheck;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Domain;
using TypeModeling.Specification;

namespace TypeModeling.Tests;

/// <summary>Option の Some と None のどちらか一方の表現と functor と monad の法則の property 検証</summary>
public sealed class OptionLaws
{
    private static Option<int> Some(int value) => Option.Some(value);

    private static Option<int> Continue(int value) =>
        value % 2 == 0 ? Option.Some(value + 1) : Option.None;

    private static Option<int> Branch(int value) =>
        value > 100 ? Option.None : Option.Some(value * 2);

    private static string Discriminate(Option<int> option) =>
        option.Value switch
        {
            Some<int> some => "Some " + some.Value,
            None => "None",
        };

    private static Option<int> AddWithEarlyReturn(Option<int> first, Option<int> second)
    {
        if (first.IsNone(out var left))
            return Option.None;

        if (second.IsNone(out var right))
            return Option.None;

        return Option.Some(left + right);
    }

    /// <summary>Some と None の網羅的な判別</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Type))]
    public void Some_and_None_are_discriminated_by_an_exhaustive_switch()
    {
        Gen.Int.Sample(value =>
            Discriminate(Some(value)) == "Some " + value && Discriminate(Option.None) == "None"
        );
    }

    /// <summary>case の値から Option への暗黙の変換による構築</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Construction))]
    public void Cases_convert_implicitly_to_the_option_that_holds_them()
    {
        Gen.Int.Sample(value =>
        {
            Option<int> found = Option.Some(value);
            Option<int> missing = Option.None;
            return found.TryGetValue(out Some<int> some)
                && some.Value == value
                && missing.TryGetValue(out None _)
                && !missing.TryGetValue(out Some<int> _);
        });
    }

    /// <summary>Some を確かめる問い合わせだけによる Some の値の取り出し</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.CaseAccess))]
    public void Some_value_is_read_only_through_a_query_that_confirms_some()
    {
        Gen.Int.Sample(value =>
            Some(value).TryGetValue(out Some<int> some)
            && some.Value == value
            && !Some(value).TryGetValue(out None _)
            && !Some(value).IsNone(out var held)
            && held == value
            && OptionSamples.None.IsNone(out _)
            && Some(value).HasValue
            && default(Option<int>).HasValue
        );
    }

    /// <summary>既定値と引数なしの構築の None</summary>
    /// <returns>確認の完了</returns>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.DefaultState))]
    public async Task Default_and_parameterless_construction_hold_None()
    {
        Option<int> missing = default;
        var constructed = new Option<int>();
        await Assert.That(missing == Option.None && constructed == Option.None).IsTrue();
        await Assert.That(missing.Value is None && missing.TryGetValue(out None _)).IsTrue();
        await Assert
            .That(
                missing.GetHashCode() == constructed.GetHashCode() && missing.ToString() == "None"
            )
            .IsTrue();
    }

    /// <summary>Map の functor identity law と composition law</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Map))]
    public void Map_satisfies_the_functor_laws()
    {
        static int F(int item) => item + 7;
        static int G(int item) => item * 3;
        OptionSamples.Options.Sample(option =>
            option.Map(item => item) == option
            && option.Map(F).Map(G) == option.Map(item => G(F(item)))
            && option.Select(F) == option.Map(F)
        );
    }

    /// <summary>Bind の monad の法則と None による次の評価の省略</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Bind))]
    public void Bind_satisfies_the_monad_laws_and_skips_the_binder_on_None()
    {
        OptionSamples.Options.Sample(option =>
        {
            var calls = 0;
            var skipped = OptionSamples.None.Bind(value =>
            {
                calls++;
                return Some(value);
            });
            return Some(option.ValueOr(0)).Bind(Continue) == Continue(option.ValueOr(0))
                && option.Bind(Some) == option
                && option.Bind(Continue).Bind(Branch)
                    == option.Bind(item => Continue(item).Bind(Branch))
                && skipped == Option.None
                && calls == 0;
        });
    }

    /// <summary>And の Some のときの与えた Option と None のときの None の返却</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Bind))]
    public void And_returns_the_next_option_only_on_Some()
    {
        OptionSamples
            .Options.Select(OptionSamples.Options)
            .Sample(
                (option, next) => option.And(next) == (option.IsNone(out _) ? Option.None : next)
            );
    }

    /// <summary>IsNone による早期 return と query 式のどちらも最初の None での停止</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.EarlyReturn))]
    public void Early_return_and_query_stop_at_the_first_None()
    {
        OptionSamples
            .Options.Select(OptionSamples.Options)
            .Sample(
                (first, second) =>
                {
                    var query = from left in first from right in second select left + right;
                    var expected =
                        first.IsNone(out var a) || second.IsNone(out var b)
                            ? OptionSamples.None
                            : Some(a + b);
                    return AddWithEarlyReturn(first, second) == expected && query == expected;
                }
            );
    }

    /// <summary>持つ case の名前と値を示す文字列表現</summary>
    [Test]
    [Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Formatting))]
    public void ToString_shows_the_case_name_and_value()
    {
        Gen.Int.Sample(value =>
            Some(value).ToString() == "Some { Value = " + value + " }"
            && OptionSamples.None.ToString() == "None"
        );
    }
}
