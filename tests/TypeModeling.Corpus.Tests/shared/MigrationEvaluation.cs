using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace TypeModeling.Corpus.Tests;

/// <summary>移行の連鎖のセルの判定</summary>
internal static class MigrationEvaluation
{
    /// <summary>節の source への段ごとの code fix のその段の版での適用と次の段への受け渡しと最後の段の版から上の各版で compile した結果の最後の形の期待との比較</summary>
    /// <param name="cell">
    /// 移行の連鎖のセル
    /// 節の出発点の節
    /// </param>
    /// <param name="chain">移行の段と最後の形の期待</param>
    /// <returns>
    /// 失敗の説明
    /// 合格のときの null
    /// </returns>
    public static async Task<string?> Failure(Cell cell, CellExpectation.Chain chain)
    {
        var (references, missing) = CorpusHost.References(cell.Runtime);
        if (missing is not null)
        {
            return missing;
        }

        var sources = new FixSources(cell.Case.Shared + cell.Section.Text, cell.Section.Library);
        var trail = new List<string>();
        foreach (var step in chain.Steps)
        {
            var environment = StepEnvironment(cell, step, references);
            var fix = step.Migration.Fix;
            var where =
                $"{step.Migration.From.Id} → {step.Migration.To.Id} の {fix.Id}({step.Version})";
            if (step.Excluded)
            {
                var reported = await CodeFixApplication
                    .Reported(sources, fix, environment)
                    .ConfigureAwait(false);
                return reported.Count == 0
                    ? null
                    : $"{where}: 仕様が除外「{cell.Case.Exclusion}」と宣言した書き方に、code fix が直す診断が出る: [{string.Join(", ", reported)}]{Trail(trail, sources)}";
            }

            var (fixedSources, failure) = await CodeFixApplication
                .Apply(sources, fix, environment)
                .ConfigureAwait(false);
            if (fixedSources is null)
            {
                return $"{where}: {failure}{Trail(trail, sources)}";
            }

            sources = fixedSources;
            trail.Add(where);
        }

        return await FinalFailure(cell, chain, sources, trail).ConfigureAwait(false);
    }

    /// <summary>段の版での code fix を適用する project の設定</summary>
    /// <param name="cell">移行の連鎖のセル</param>
    /// <param name="step">移行の段</param>
    /// <param name="references">セルの実行時の metadata の参照</param>
    /// <returns>段の版の設定と host の generator・analyzer・code fix</returns>
    private static FixEnvironment StepEnvironment(
        Cell cell,
        ChainStep step,
        ImmutableArray<MetadataReference> references
    )
    {
        var (parseOptions, options) = CellCompilation.Options(
            step.Version,
            cell.Runtime,
            cell.Case.Enabled,
            cell.Nullable,
            Tooling.Library
        );
        return new FixEnvironment(
            parseOptions,
            options,
            references,
            CorpusHost.Generators,
            CorpusHost.Analyzers,
            CorpusHost.CodeFixes
        );
    }

    /// <summary>最後の段の版から上の各版で移行した source を compile した結果の最後の形の期待との比較</summary>
    /// <param name="cell">移行の連鎖のセル</param>
    /// <param name="chain">移行の段と最後の形の期待</param>
    /// <param name="sources">全ての段を適用した source</param>
    /// <param name="trail">適用した段</param>
    /// <returns>
    /// 失敗の説明
    /// 合格のときの null
    /// </returns>
    private static async Task<string?> FinalFailure(
        Cell cell,
        CellExpectation.Chain chain,
        FixSources sources,
        IReadOnlyList<string> trail
    )
    {
        foreach (var final in chain.Finals)
        {
            var (compiled, unavailable) = await CellCompilation
                .Compile(
                    sources.Source,
                    sources.Library,
                    final.Version,
                    cell.Runtime,
                    cell.Case.Enabled,
                    Tooling.Library,
                    cell.Nullable
                )
                .ConfigureAwait(false);
            if (compiled is null)
            {
                return unavailable;
            }

            if (
                await CellEvaluation
                    .Disagreement(final.Expected, compiled, cell.Runtime, Tooling.Library)
                    .ConfigureAwait(false) is
                { } disagreement
            )
            {
                return $"移行した source が {final.Version} で {chain.Steps[^1].Migration.To.Id} の期待と違う。{disagreement}{Trail(trail, sources)}";
            }
        }

        return null;
    }

    private static string Trail(IReadOnlyList<string> applied, FixSources sources) =>
        $"\n適用した段: [{string.Join(", ", applied)}]\nその時点の source:\n{sources.Library}{sources.Source}";
}
