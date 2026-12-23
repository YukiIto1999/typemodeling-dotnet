using System.Collections.Concurrent;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>corpus の全てのセルを、この host のコンパイラで仕様と照らす</summary>
/// <remarks>
/// key は「corpus:{コンパイラ}:{能力}/{case}/{節か移行の連鎖}@{版}/{実行時}」(差分の oracle は末尾に「/oracle」)と
/// 「corpus-coverage:{能力}/{形か移行の連鎖}」「corpus-coverage:{能力}/{case}/oracle」。
/// まだ満たさないものは保留の台帳(verification/pending/corpus.tsv と corpus-coverage.tsv)に載せる
/// </remarks>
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

    /// <summary>corpus の検査を持つ能力の全ての形に case の節があり、全ての出発点の移行の連鎖と、ライブラリの形の case の差分の oracle をセルが確かめる</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Every_form_and_migration_of_the_specification_is_covered()
    {
        var mismatches = Pending.Reconcile(CorpusCoverage.Scope, CorpusCoverage.Outcome(CorpusCases.All));

        await Assert.That(string.Join("\n", mismatches)).IsEmpty();
    }
}
