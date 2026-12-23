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
            var (parseOptions, options) = CellCompilation.Options(step.Version, cell.Runtime, cell.Case.Enabled, cell.Nullable, Tooling.Library);
            var environment = new FixEnvironment(parseOptions, options, references, CorpusHost.Generators, CorpusHost.Analyzers, CorpusHost.CodeFixes);
            var fix = step.Migration.Fix;
            var where = $"{step.Migration.From.Id} → {step.Migration.To.Id} の {fix.Id}({step.Version})";
            if (step.Excluded)
            {
                var reported = await CodeFixApplication.Reported(sources, fix, environment).ConfigureAwait(false);
                return reported.Count == 0
                    ? null
                    : $"{where}: 仕様が除外「{cell.Case.Exclusion}」と宣言した書き方に、code fix が直す診断が出る: [{string.Join(", ", reported)}]{Trail(trail, sources)}";
            }

            var (fixedSources, failure) = await CodeFixApplication.Apply(sources, fix, environment).ConfigureAwait(false);
            if (fixedSources is null)
            {
                return $"{where}: {failure}{Trail(trail, sources)}";
            }

            sources = fixedSources;
            trail.Add(where);
        }

        foreach (var final in chain.Finals)
        {
            var (compiled, unavailable) = await CellCompilation
                .Compile(sources.Source, sources.Library, final.Version, cell.Runtime, cell.Case.Enabled, Tooling.Library, cell.Nullable)
                .ConfigureAwait(false);
            if (compiled is null)
            {
                return unavailable;
            }

            if (await CellEvaluation.Disagreement(final.Expected, compiled, cell.Runtime, Tooling.Library).ConfigureAwait(false) is { } disagreement)
            {
                return $"移行した source が {final.Version} で {chain.Steps[^1].Migration.To.Id} の期待と違う。{disagreement}{Trail(trail, sources)}";
            }
        }

        return null;
    }

    private static string Trail(IReadOnlyList<string> applied, FixSources sources) =>
        $"\n適用した段: [{string.Join(", ", applied)}]\nその時点の source:\n{sources.Library}{sources.Source}";
}
