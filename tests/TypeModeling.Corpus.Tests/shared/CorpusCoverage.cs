using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>仕様の形と移行を corpus が覆うことの照合</summary>
/// <remarks>
/// key は形が「corpus-coverage:{能力}/{形}」、移行が「corpus-coverage:{能力}/{前の形}&gt;{後の形}」。
/// 形は corpus の検査を持つ能力の帯が提供する形と、提供できない帯が検出を確かめる試行の形で、どれかの case にその節があれば覆う。
/// 移行は全ての能力の帯の境界の移行と廃止を予告中の形の移行で、前と後の形の節を両方持ち、移行する case があれば覆う
/// </remarks>
internal static class CorpusCoverage
{
    /// <summary>この照合の key の先頭</summary>
    public const string Scope = "corpus-coverage:";

    /// <summary>case が仕様の形と移行を覆うかの結果</summary>
    /// <param name="cases">case</param>
    /// <returns>評価した key と、覆わない key</returns>
    public static CheckOutcome Outcome(IReadOnlyList<CorpusCase> cases)
    {
        var written = cases
            .SelectMany(@case => @case.Sections.Select(section => $"{Scope}{@case.CapabilityId}/{section.FormId}"))
            .ToHashSet(StringComparer.Ordinal);
        var capabilities = Catalog.Current.Capabilities.Select(entry => entry.Value).ToArray();
        var forms = capabilities
            .Where(capability => capability.Verifications.Contains(Verification.Corpus))
            .SelectMany(capability => CorpusCells.FormIds(capability).Select(form => $"{Scope}{capability.Id}/{form}"))
            .ToArray();
        var migrations = capabilities
            .SelectMany(capability =>
                CorpusCells
                    .Migrations(capability)
                    .Select(migration =>
                        (
                            Key: $"{Scope}{capability.Id}/{migration.From.Id}>{migration.To.Id}",
                            Covered: cases.Any(@case => @case.CapabilityId == capability.Id && @case.Migrates && CorpusCells.Covers(@case, migration))
                        )
                    )
            )
            .ToArray();
        var failures = forms
            .Where(key => !written.Contains(key))
            .Select(key => (Key: key, Reason: "どの case にもこの形の節が無い"))
            .Concat(
                migrations.Where(migration => !migration.Covered).Select(migration => (migration.Key, Reason: "前と後の形の節を両方持ち、移行する case が無い"))
            )
            .ToDictionary(failure => failure.Key, failure => failure.Reason, StringComparer.Ordinal);
        return new CheckOutcome([.. forms, .. migrations.Select(migration => migration.Key)], failures);
    }
}
