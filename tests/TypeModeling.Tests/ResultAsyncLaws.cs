using TypeModeling.Domain;
using TypeModeling.Specification;
using TUnit.Core;

namespace TypeModeling.Tests;

/// <summary>Result の非同期の写像、連結、失敗の写像、代わりの選択、取り出し、畳み込みが同期の版と同じ結果を返すことの検証</summary>
[Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Async))]
public sealed class ResultAsyncLaws
{
    private static int Scale(int value) => value * 10 + 1;

    private static int Length(string failure) => failure.Length;

    private static Result<int, string> Half(int value) => value % 2 == 0 ? Result.Succeeded(value / 2) : Result.Failed("odd");

    private static Result<int, int> Recover(string failure) => failure.Length > 2 ? Result.Failed(failure.Length) : Result.Succeeded(-failure.Length);

    /// <summary>MapAsync は Task と ValueTask の全ての組み合わせで Map と同じ結果を返す</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task MapAsync_agrees_with_Map()
    {
        foreach (var result in ResultSamples.Fixed)
        {
            Result<int, string>[] variants =
            [
                await AsyncSamples.Task(result).MapAsync(Scale),
                await AsyncSamples.Task(result).MapAsync(value => AsyncSamples.Task(Scale(value))),
                await AsyncSamples.Task(result).MapAsync(value => AsyncSamples.Value(Scale(value))),
                await AsyncSamples.Value(result).MapAsync(Scale),
                await AsyncSamples.Value(result).MapAsync(value => AsyncSamples.Task(Scale(value))),
                await AsyncSamples.Value(result).MapAsync(value => AsyncSamples.Value(Scale(value))),
                await result.MapAsync(value => AsyncSamples.Task(Scale(value))),
                await result.MapAsync(value => AsyncSamples.Value(Scale(value))),
            ];
            await AsyncSamples.AllEqual(variants, result.Map(Scale));
        }
    }

    /// <summary>BindAsync は Task と ValueTask の全ての組み合わせで Bind と同じ結果を返す</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task BindAsync_agrees_with_Bind()
    {
        foreach (var result in ResultSamples.Fixed)
        {
            Result<int, string>[] variants =
            [
                await AsyncSamples.Task(result).BindAsync(Half),
                await AsyncSamples.Task(result).BindAsync(value => AsyncSamples.Task(Half(value))),
                await AsyncSamples.Task(result).BindAsync(value => AsyncSamples.Value(Half(value))),
                await AsyncSamples.Value(result).BindAsync(Half),
                await AsyncSamples.Value(result).BindAsync(value => AsyncSamples.Task(Half(value))),
                await AsyncSamples.Value(result).BindAsync(value => AsyncSamples.Value(Half(value))),
                await result.BindAsync(value => AsyncSamples.Task(Half(value))),
                await result.BindAsync(value => AsyncSamples.Value(Half(value))),
            ];
            await AsyncSamples.AllEqual(variants, result.Bind(Half));
        }
    }

    /// <summary>MapFailureAsync は Task と ValueTask の全ての組み合わせで MapFailure と同じ結果を返す</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task MapFailureAsync_agrees_with_MapFailure()
    {
        foreach (var result in ResultSamples.Fixed)
        {
            Result<int, int>[] variants =
            [
                await AsyncSamples.Task(result).MapFailureAsync(Length),
                await AsyncSamples.Task(result).MapFailureAsync(failure => AsyncSamples.Task(Length(failure))),
                await AsyncSamples.Task(result).MapFailureAsync(failure => AsyncSamples.Value(Length(failure))),
                await AsyncSamples.Value(result).MapFailureAsync(Length),
                await AsyncSamples.Value(result).MapFailureAsync(failure => AsyncSamples.Task(Length(failure))),
                await AsyncSamples.Value(result).MapFailureAsync(failure => AsyncSamples.Value(Length(failure))),
                await result.MapFailureAsync(failure => AsyncSamples.Task(Length(failure))),
                await result.MapFailureAsync(failure => AsyncSamples.Value(Length(failure))),
            ];
            await AsyncSamples.AllEqual(variants, result.MapFailure(Length));
        }
    }

    /// <summary>OrElseAsync は Task と ValueTask の全ての組み合わせで OrElse と同じ結果を返す</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task OrElseAsync_agrees_with_OrElse()
    {
        foreach (var result in ResultSamples.Fixed)
        {
            Result<int, int>[] variants =
            [
                await AsyncSamples.Task(result).OrElseAsync(Recover),
                await AsyncSamples.Task(result).OrElseAsync(failure => AsyncSamples.Task(Recover(failure))),
                await AsyncSamples.Task(result).OrElseAsync(failure => AsyncSamples.Value(Recover(failure))),
                await AsyncSamples.Value(result).OrElseAsync(Recover),
                await AsyncSamples.Value(result).OrElseAsync(failure => AsyncSamples.Task(Recover(failure))),
                await AsyncSamples.Value(result).OrElseAsync(failure => AsyncSamples.Value(Recover(failure))),
                await result.OrElseAsync(failure => AsyncSamples.Task(Recover(failure))),
                await result.OrElseAsync(failure => AsyncSamples.Value(Recover(failure))),
            ];
            await AsyncSamples.AllEqual(variants, result.OrElse(Recover));
        }
    }

    /// <summary>ValueOrAsync は Task と ValueTask の全ての組み合わせで ValueOr と同じ値を返す</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task ValueOrAsync_agrees_with_ValueOr()
    {
        foreach (var result in ResultSamples.Fixed)
        {
            int[] fixedFallback =
            [
                await AsyncSamples.Task(result).ValueOrAsync(99),
                await AsyncSamples.Value(result).ValueOrAsync(99),
            ];
            int[] computedFallback =
            [
                await AsyncSamples.Task(result).ValueOrAsync(Length),
                await AsyncSamples.Task(result).ValueOrAsync(failure => AsyncSamples.Task(Length(failure))),
                await AsyncSamples.Task(result).ValueOrAsync(failure => AsyncSamples.Value(Length(failure))),
                await AsyncSamples.Value(result).ValueOrAsync(Length),
                await AsyncSamples.Value(result).ValueOrAsync(failure => AsyncSamples.Task(Length(failure))),
                await AsyncSamples.Value(result).ValueOrAsync(failure => AsyncSamples.Value(Length(failure))),
                await result.ValueOrAsync(failure => AsyncSamples.Task(Length(failure))),
                await result.ValueOrAsync(failure => AsyncSamples.Value(Length(failure))),
            ];
            await AsyncSamples.AllEqual(fixedFallback, result.ValueOr(99));
            await AsyncSamples.AllEqual(computedFallback, result.ValueOr(Length));
        }
    }

    /// <summary>MatchAsync は Task と ValueTask の全ての組み合わせで Match と同じ値を返す</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task MatchAsync_agrees_with_Match()
    {
        foreach (var result in ResultSamples.Fixed)
        {
            int[] variants =
            [
                await AsyncSamples.Task(result).MatchAsync(Scale, Length),
                await AsyncSamples.Task(result).MatchAsync(value => AsyncSamples.Task(Scale(value)), failure => AsyncSamples.Task(Length(failure))),
                await AsyncSamples.Task(result).MatchAsync(value => AsyncSamples.Value(Scale(value)), failure => AsyncSamples.Value(Length(failure))),
                await AsyncSamples.Value(result).MatchAsync(Scale, Length),
                await AsyncSamples.Value(result).MatchAsync(value => AsyncSamples.Task(Scale(value)), failure => AsyncSamples.Task(Length(failure))),
                await AsyncSamples.Value(result).MatchAsync(value => AsyncSamples.Value(Scale(value)), failure => AsyncSamples.Value(Length(failure))),
                await result.MatchAsync(value => AsyncSamples.Task(Scale(value)), failure => AsyncSamples.Task(Length(failure))),
                await result.MatchAsync(value => AsyncSamples.Value(Scale(value)), failure => AsyncSamples.Value(Length(failure))),
            ];
            await AsyncSamples.AllEqual(variants, result.Match(Scale, Length));
        }
    }
}
