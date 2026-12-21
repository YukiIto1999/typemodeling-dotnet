using System.Collections.Concurrent;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>corpus の全てのセルを、この host のコンパイラで仕様と照らす</summary>
/// <remarks>key は「corpus:{コンパイラ}:{能力}/{case}/{形}@{版}/{実行時}」。まだ満たさないセルは保留の台帳(verification/pending/corpus.tsv)に載せる</remarks>
public sealed class CorpusTests
{
    /// <summary>全てのセルが期待どおりに compile して動き、case に書き誤りが無い</summary>
    /// <remarks>失敗の出力に食い違いを全て並べるため、一つの文字列にして比べる</remarks>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Every_cell_agrees_with_the_specification()
    {
        var plan = CorpusCells.Plan(CorpusHost.Compiler, CorpusCases.All);
        var failures = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
        await Parallel.ForEachAsync(
            plan.Cells,
            async (cell, _) =>
            {
                if (await CellEvaluation.Failure(cell).ConfigureAwait(false) is { } failure)
                {
                    failures[cell.Key] = failure;
                }
            }
        );

        var mismatches = Pending.Reconcile(CorpusHost.Scope, new CheckOutcome([.. plan.Cells.Select(cell => cell.Key)], failures));

        await Assert.That(string.Join("\n", plan.Errors.Concat(mismatches))).IsEmpty();
    }
}
