using TypeModeling.Domain;
using TypeModeling.Specification;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Tests;

/// <summary>Result の非同期の副作用、query 式、Traverse が同期の版と同じ結果を返すことの検証</summary>
[Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Async))]
public sealed class ResultAsyncQueryLaws
{
    private static Result<int, string> Parse(int value) => value < 0 ? Result.Failed("negative") : Result.Succeeded(value);

    /// <summary>TapAsync は成功のときだけ動作を当て、元の Result を返す</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task TapAsync_runs_the_action_only_on_a_success()
    {
        foreach (var result in ResultSamples.Fixed)
        {
            var seen = new List<int>();
            Result<int, string>[] variants =
            [
                await AsyncSamples.Task(result).TapAsync(seen.Add),
                await AsyncSamples.Task(result).TapAsync(value => { seen.Add(value); return System.Threading.Tasks.Task.CompletedTask; }),
                await AsyncSamples.Task(result).TapAsync(value => { seen.Add(value); return default(ValueTask); }),
                await AsyncSamples.Value(result).TapAsync(seen.Add),
                await AsyncSamples.Value(result).TapAsync(value => { seen.Add(value); return System.Threading.Tasks.Task.CompletedTask; }),
                await AsyncSamples.Value(result).TapAsync(value => { seen.Add(value); return default(ValueTask); }),
                await result.TapAsync(value => { seen.Add(value); return System.Threading.Tasks.Task.CompletedTask; }),
                await result.TapAsync(value => { seen.Add(value); return default(ValueTask); }),
            ];
            await AsyncSamples.AllEqual(variants, result);
            var expected = result.IsFailed(out _, out var held) ? [] : Enumerable.Repeat(held, variants.Length);
            await Assert.That(seen.SequenceEqual(expected)).IsTrue();
        }
    }

    /// <summary>Task と ValueTask の Result の query 式は同期の query 式と同じ結果を返す</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Query_expressions_over_tasks_agree_with_the_synchronous_query()
    {
        foreach (var result in ResultSamples.Fixed)
        {
            var expected = from value in result from next in Parse(value - 1) select value + next;
            // ValueTask を返す query は、CA2012 が query の翻訳を通して await を見ないので、C# が query 式を翻訳した呼び出しで書く。
            // 翻訳は束縛の前の構文の書き換えなので、同じ Select と SelectMany の overload を呼ぶ
            Result<int, string>[] variants =
            [
                await (from value in AsyncSamples.Task(result) from next in Parse(value - 1) select value + next),
                await (from value in AsyncSamples.Task(result) from next in AsyncSamples.Task(Parse(value - 1)) select value + next),
                await (from value in AsyncSamples.Task(result) from next in AsyncSamples.Value(Parse(value - 1)) select value + next),
                await AsyncSamples.Value(result).SelectMany(value => Parse(value - 1), (value, next) => value + next),
                await (from value in AsyncSamples.Value(result) from next in AsyncSamples.Task(Parse(value - 1)) select value + next),
                await AsyncSamples.Value(result).SelectMany(value => AsyncSamples.Value(Parse(value - 1)), (value, next) => value + next),
                await (from value in result from next in AsyncSamples.Task(Parse(value - 1)) select value + next),
                await result.SelectMany(value => AsyncSamples.Value(Parse(value - 1)), (value, next) => value + next),
            ];
            Result<int, string>[] selected =
            [
                await (from value in AsyncSamples.Task(result) select value + 1),
                await AsyncSamples.Value(result).Select(value => value + 1),
            ];
            await AsyncSamples.AllEqual(variants, expected);
            await AsyncSamples.AllEqual(selected, result.Map(value => value + 1));
        }
    }

    /// <summary>TraverseAsync は Traverse と同じ結果を返し、最初の失敗の後の要素を評価しない</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task TraverseAsync_agrees_with_Traverse_and_stops_at_the_first_failure()
    {
        int[][] sources = [[], [1, 2, 3], [1, -1, 3], [-1, 2]];
        foreach (var source in sources)
        {
            var expected = source.Traverse(Parse).Map(items => string.Join(",", items));
            var taskCalls = 0;
            var valueCalls = 0;
            var viaTask = await source.TraverseAsync(value => { taskCalls++; return AsyncSamples.Task(Parse(value)); });
            var viaValue = await source.TraverseAsync(value => { valueCalls++; return AsyncSamples.Value(Parse(value)); });
            var firstFailure = Array.FindIndex(source, value => value < 0);
            var evaluated = firstFailure < 0 ? source.Length : firstFailure + 1;
            await AsyncSamples.AllEqual([viaTask.Map(items => string.Join(",", items)), viaValue.Map(items => string.Join(",", items))], expected);
            await Assert.That(taskCalls == evaluated && valueCalls == evaluated).IsTrue();
        }
    }
}
