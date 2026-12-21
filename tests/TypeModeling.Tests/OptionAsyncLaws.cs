using TypeModeling.Domain;
using TypeModeling.Specification;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Tests;

/// <summary>Option の非同期の写像、連結、代わりの選択、取り出しが同期の版と同じ結果を返すことの検証</summary>
[Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Async))]
public sealed class OptionAsyncLaws
{
    private static Option<int> Half(int value) => value % 2 == 0 ? Option.Some(value / 2) : Option.None;

    /// <summary>MapAsync は Task と ValueTask の全ての組み合わせで Map と同じ結果を返す</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task MapAsync_agrees_with_Map()
    {
        static int F(int value) => value * 10 + 1;
        foreach (var option in OptionSamples.Fixed)
        {
            var expected = option.Map(F);
            Option<int>[] variants =
            [
                await AsyncSamples.Task(option).MapAsync(F),
                await AsyncSamples.Task(option).MapAsync(value => AsyncSamples.Task(F(value))),
                await AsyncSamples.Task(option).MapAsync(value => AsyncSamples.Value(F(value))),
                await AsyncSamples.Value(option).MapAsync(F),
                await AsyncSamples.Value(option).MapAsync(value => AsyncSamples.Task(F(value))),
                await AsyncSamples.Value(option).MapAsync(value => AsyncSamples.Value(F(value))),
                await option.MapAsync(value => AsyncSamples.Task(F(value))),
                await option.MapAsync(value => AsyncSamples.Value(F(value))),
            ];
            await AsyncSamples.AllEqual(variants, expected);
        }
    }

    /// <summary>BindAsync は Task と ValueTask の全ての組み合わせで Bind と同じ結果を返す</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task BindAsync_agrees_with_Bind()
    {
        foreach (var option in OptionSamples.Fixed)
        {
            var expected = option.Bind(Half);
            Option<int>[] variants =
            [
                await AsyncSamples.Task(option).BindAsync(Half),
                await AsyncSamples.Task(option).BindAsync(value => AsyncSamples.Task(Half(value))),
                await AsyncSamples.Task(option).BindAsync(value => AsyncSamples.Value(Half(value))),
                await AsyncSamples.Value(option).BindAsync(Half),
                await AsyncSamples.Value(option).BindAsync(value => AsyncSamples.Task(Half(value))),
                await AsyncSamples.Value(option).BindAsync(value => AsyncSamples.Value(Half(value))),
                await option.BindAsync(value => AsyncSamples.Task(Half(value))),
                await option.BindAsync(value => AsyncSamples.Value(Half(value))),
            ];
            await AsyncSamples.AllEqual(variants, expected);
        }
    }

    /// <summary>OrElseAsync は Task と ValueTask の全ての組み合わせで OrElse と同じ結果を返す</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task OrElseAsync_agrees_with_OrElse()
    {
        static Option<int> Alternative() => Option.Some(99);
        foreach (var option in OptionSamples.Fixed)
        {
            var expected = option.OrElse(Alternative);
            Option<int>[] variants =
            [
                await AsyncSamples.Task(option).OrElseAsync(Alternative),
                await AsyncSamples.Task(option).OrElseAsync(() => AsyncSamples.Task(Alternative())),
                await AsyncSamples.Task(option).OrElseAsync(() => AsyncSamples.Value(Alternative())),
                await AsyncSamples.Value(option).OrElseAsync(Alternative),
                await AsyncSamples.Value(option).OrElseAsync(() => AsyncSamples.Task(Alternative())),
                await AsyncSamples.Value(option).OrElseAsync(() => AsyncSamples.Value(Alternative())),
                await option.OrElseAsync(() => AsyncSamples.Task(Alternative())),
                await option.OrElseAsync(() => AsyncSamples.Value(Alternative())),
            ];
            await AsyncSamples.AllEqual(variants, expected);
        }
    }

    /// <summary>ValueOrAsync は Task と ValueTask の全ての組み合わせで ValueOr と同じ値を返す</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task ValueOrAsync_agrees_with_ValueOr()
    {
        static int Fallback() => -1;
        foreach (var option in OptionSamples.Fixed)
        {
            var expected = option.ValueOr(Fallback);
            int[] variants =
            [
                await AsyncSamples.Task(option).ValueOrAsync(-1),
                await AsyncSamples.Task(option).ValueOrAsync(Fallback),
                await AsyncSamples.Task(option).ValueOrAsync(() => AsyncSamples.Task(Fallback())),
                await AsyncSamples.Task(option).ValueOrAsync(() => AsyncSamples.Value(Fallback())),
                await AsyncSamples.Value(option).ValueOrAsync(-1),
                await AsyncSamples.Value(option).ValueOrAsync(Fallback),
                await AsyncSamples.Value(option).ValueOrAsync(() => AsyncSamples.Task(Fallback())),
                await AsyncSamples.Value(option).ValueOrAsync(() => AsyncSamples.Value(Fallback())),
                await option.ValueOrAsync(() => AsyncSamples.Task(Fallback())),
                await option.ValueOrAsync(() => AsyncSamples.Value(Fallback())),
            ];
            await AsyncSamples.AllEqual(variants, expected);
        }
    }

    /// <summary>MatchAsync は Task と ValueTask の全ての組み合わせで Match と同じ値を返す</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task MatchAsync_agrees_with_Match()
    {
        static string OnSome(int value) => "some " + value;
        static string OnNone() => "none";
        foreach (var option in OptionSamples.Fixed)
        {
            var expected = option.Match(OnSome, OnNone);
            string[] variants =
            [
                await AsyncSamples.Task(option).MatchAsync(OnSome, OnNone),
                await AsyncSamples.Task(option).MatchAsync(value => AsyncSamples.Task(OnSome(value)), () => AsyncSamples.Task(OnNone())),
                await AsyncSamples.Task(option).MatchAsync(value => AsyncSamples.Value(OnSome(value)), () => AsyncSamples.Value(OnNone())),
                await AsyncSamples.Value(option).MatchAsync(OnSome, OnNone),
                await AsyncSamples.Value(option).MatchAsync(value => AsyncSamples.Task(OnSome(value)), () => AsyncSamples.Task(OnNone())),
                await AsyncSamples.Value(option).MatchAsync(value => AsyncSamples.Value(OnSome(value)), () => AsyncSamples.Value(OnNone())),
                await option.MatchAsync(value => AsyncSamples.Task(OnSome(value)), () => AsyncSamples.Task(OnNone())),
                await option.MatchAsync(value => AsyncSamples.Value(OnSome(value)), () => AsyncSamples.Value(OnNone())),
            ];
            await AsyncSamples.AllEqual(variants, expected);
        }
    }
}
