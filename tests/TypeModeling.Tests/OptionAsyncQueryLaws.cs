using TypeModeling.Domain;
using TypeModeling.Specification;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Tests;

/// <summary>Option の非同期の絞り込み、副作用、query 式、Traverse が同期の版と同じ結果を返すことの検証</summary>
[Verifies(typeof(OptionCapabilities), nameof(OptionCapabilities.Async))]
public sealed class OptionAsyncQueryLaws
{
    private static bool Even(int value) => value % 2 == 0;

    private static Option<int> Parse(int value) => value < 0 ? Option.None : Option.Some(value);

    /// <summary>FilterAsync は Task と ValueTask の全ての組み合わせで Filter と同じ結果を返す</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task FilterAsync_agrees_with_Filter()
    {
        foreach (var option in OptionSamples.Fixed)
        {
            var expected = option.Filter(Even);
            Option<int>[] variants =
            [
                await AsyncSamples.Task(option).FilterAsync(Even),
                await AsyncSamples.Task(option).FilterAsync(value => AsyncSamples.Task(Even(value))),
                await AsyncSamples.Task(option).FilterAsync(value => AsyncSamples.Value(Even(value))),
                await AsyncSamples.Value(option).FilterAsync(Even),
                await AsyncSamples.Value(option).FilterAsync(value => AsyncSamples.Task(Even(value))),
                await AsyncSamples.Value(option).FilterAsync(value => AsyncSamples.Value(Even(value))),
                await option.FilterAsync(value => AsyncSamples.Task(Even(value))),
                await option.FilterAsync(value => AsyncSamples.Value(Even(value))),
            ];
            await AsyncSamples.AllEqual(variants, expected);
        }
    }

    /// <summary>TapAsync は Some のときだけ動作を当て、元の Option を返す</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task TapAsync_runs_the_action_only_on_Some()
    {
        foreach (var option in OptionSamples.Fixed)
        {
            var seen = new List<int>();
            Option<int>[] variants =
            [
                await AsyncSamples.Task(option).TapAsync(seen.Add),
                await AsyncSamples.Task(option).TapAsync(value => { seen.Add(value); return System.Threading.Tasks.Task.CompletedTask; }),
                await AsyncSamples.Task(option).TapAsync(value => { seen.Add(value); return default(ValueTask); }),
                await AsyncSamples.Value(option).TapAsync(seen.Add),
                await AsyncSamples.Value(option).TapAsync(value => { seen.Add(value); return System.Threading.Tasks.Task.CompletedTask; }),
                await AsyncSamples.Value(option).TapAsync(value => { seen.Add(value); return default(ValueTask); }),
                await option.TapAsync(value => { seen.Add(value); return System.Threading.Tasks.Task.CompletedTask; }),
                await option.TapAsync(value => { seen.Add(value); return default(ValueTask); }),
            ];
            await AsyncSamples.AllEqual(variants, option);
            var expected = option.IsNone(out var held) ? [] : Enumerable.Repeat(held, variants.Length);
            await Assert.That(seen.SequenceEqual(expected)).IsTrue();
        }
    }

    /// <summary>Task と ValueTask の Option の query 式は同期の query 式と同じ結果を返す</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Query_expressions_over_tasks_agree_with_the_synchronous_query()
    {
        foreach (var option in OptionSamples.Fixed)
        {
            var expected = from value in option from half in Parse(value - 1) select value + half;
            // ValueTask を返す query は、CA2012 が query の翻訳を通して await を見ないので、C# が query 式を翻訳した呼び出しで書く。
            // 翻訳は束縛の前の構文の書き換えなので、同じ Select と SelectMany の overload を呼ぶ
            Option<int>[] variants =
            [
                await (from value in AsyncSamples.Task(option) from half in Parse(value - 1) select value + half),
                await (from value in AsyncSamples.Task(option) from half in AsyncSamples.Task(Parse(value - 1)) select value + half),
                await (from value in AsyncSamples.Task(option) from half in AsyncSamples.Value(Parse(value - 1)) select value + half),
                await AsyncSamples.Value(option).SelectMany(value => Parse(value - 1), (value, half) => value + half),
                await (from value in AsyncSamples.Value(option) from half in AsyncSamples.Task(Parse(value - 1)) select value + half),
                await AsyncSamples.Value(option).SelectMany(value => AsyncSamples.Value(Parse(value - 1)), (value, half) => value + half),
                await (from value in option from half in AsyncSamples.Task(Parse(value - 1)) select value + half),
                await option.SelectMany(value => AsyncSamples.Value(Parse(value - 1)), (value, half) => value + half),
            ];
            await AsyncSamples.AllEqual(variants, expected);
            await Assert.That(await (from value in AsyncSamples.Task(option) select value + 1)).IsEqualTo(option.Map(value => value + 1));
            await Assert.That(await AsyncSamples.Value(option).Select(value => value + 1)).IsEqualTo(option.Map(value => value + 1));
        }
    }

    /// <summary>TraverseAsync は Traverse と同じ結果を返し、最初の None の後の要素を評価しない</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task TraverseAsync_agrees_with_Traverse_and_stops_at_the_first_None()
    {
        int[][] sources = [[], [1, 2, 3], [1, -1, 3], [-1, 2]];
        foreach (var source in sources)
        {
            var expected = source.Traverse(Parse).Map(items => string.Join(",", items));
            var taskCalls = 0;
            var valueCalls = 0;
            var viaTask = await source.TraverseAsync(value => { taskCalls++; return AsyncSamples.Task(Parse(value)); });
            var viaValue = await source.TraverseAsync(value => { valueCalls++; return AsyncSamples.Value(Parse(value)); });
            var firstNone = Array.FindIndex(source, value => value < 0);
            var evaluated = firstNone < 0 ? source.Length : firstNone + 1;
            await Assert.That(viaTask.Map(items => string.Join(",", items))).IsEqualTo(expected);
            await Assert.That(viaValue.Map(items => string.Join(",", items))).IsEqualTo(expected);
            await Assert.That(taskCalls == evaluated && valueCalls == evaluated).IsTrue();
        }
    }
}
