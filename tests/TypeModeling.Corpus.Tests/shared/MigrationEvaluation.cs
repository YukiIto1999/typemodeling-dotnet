namespace TypeModeling.Corpus.Tests;

/// <summary>移行のセルの判定</summary>
internal static class MigrationEvaluation
{
    /// <summary>前の形の節に移行の code fix を適用し、直した source を後の形の節の期待と比べる</summary>
    /// <param name="cell">移行のセル。節は前の形の節</param>
    /// <param name="migrated">移行と後の形の節の期待</param>
    /// <returns>失敗の説明。合格なら null</returns>
    public static async Task<string?> Failure(Cell cell, CellExpectation.Migrated migrated)
    {
        var (references, missing) = CorpusHost.References(cell.Runtime);
        if (missing is not null)
        {
            return missing;
        }

        var (parseOptions, options) = CellCompilation.Options(cell.Version, cell.Runtime, cell.Case.Enabled);
        var environment = new FixEnvironment(parseOptions, options, references, CorpusHost.Generators, CorpusHost.Analyzers, CorpusHost.CodeFixes);
        var sources = new FixSources(cell.Case.Shared + cell.Section.Text, cell.Section.Library);
        var fix = migrated.Migration.Fix;
        if (migrated.Expected is null)
        {
            var reported = await CodeFixApplication.Reported(sources, fix, environment).ConfigureAwait(false);
            return reported.Count == 0 ? null : $"移行しない case に {fix.Id} が直す診断が出る: [{string.Join(", ", reported)}]";
        }

        var (fixedSources, failure) = await CodeFixApplication.Apply(sources, fix, environment).ConfigureAwait(false);
        if (fixedSources is null)
        {
            return failure;
        }

        var (compiled, unavailable) = await CellCompilation
            .Compile(fixedSources.Source, fixedSources.Library, cell.Version, cell.Runtime, cell.Case.Enabled, withAnalyzers: true)
            .ConfigureAwait(false);
        if (compiled is null)
        {
            return unavailable;
        }

        return CellEvaluation.Disagreement(migrated.Expected, compiled, cell.Runtime) is { } disagreement
            ? $"直した source が {migrated.Migration.To.Id} の期待と違う。{disagreement}\n直した source:\n{fixedSources.Library}{fixedSources.Source}"
            : null;
    }
}
