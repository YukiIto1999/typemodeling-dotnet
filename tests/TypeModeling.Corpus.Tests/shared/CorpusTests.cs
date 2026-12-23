using System.Collections.Concurrent;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>corpus の全てのセルのこの host のコンパイラでの仕様との照合</summary>
/// <remarks>
/// key の「corpus:{コンパイラ}:{能力}/{case}/{節か移行の連鎖}@{版}/{実行時}」(差分の oracle は末尾に「/oracle」)
/// key の「corpus-coverage:{能力}/{形か移行の連鎖}」と「corpus-coverage:{能力}/{case}/oracle」
/// まだ満たさないものの載せ先の保留の台帳(verification/pending/corpus.tsv と corpus-coverage.tsv)
/// </remarks>
public sealed class CorpusTests
{
    /// <summary>全てのセルの期待どおりの compile と動作と case の書き誤りの無さ</summary>
    /// <remarks>
    /// 一つの文字列にした比較
    /// 理由: 失敗の出力への食い違いの全ての列挙
    /// </remarks>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Every_cell_agrees_with_the_specification()
    {
        var plan = CorpusCells.Plan(CorpusHost.Compiler, CorpusCases.All);
        var failures = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
        await Parallel.ForEachAsync(plan.Cells, async (cell, _) =>
        {
            if (await CellEvaluation.Failure(cell).ConfigureAwait(false) is { } failure)
            {
                failures[cell.Key] = failure;
            }
        });

        var mismatches = Pending.Reconcile(
            CorpusHost.Scope,
            new CheckOutcome([.. plan.Cells.Select(cell => cell.Key)], failures)
        );

        await Assert.That(string.Join("\n", plan.Errors.Concat(mismatches))).IsEmpty();
    }

    /// <summary>corpus の検査を持つ能力の全ての形の case の節と全ての出発点の移行の連鎖とライブラリの形の case の差分の oracle のセルによる確認</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Every_form_and_migration_of_the_specification_is_covered()
    {
        var mismatches = Pending.Reconcile(
            CorpusCoverage.Scope,
            CorpusCoverage.Outcome(CorpusCases.All)
        );

        await Assert.That(string.Join("\n", mismatches)).IsEmpty();
    }
}
