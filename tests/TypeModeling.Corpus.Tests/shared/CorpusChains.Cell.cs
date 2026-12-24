using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>移行の連鎖からのセルと最後の形の期待の組み立て</summary>
internal static partial class CorpusChains
{
    private static Cell Cell(
        Compiler compiler,
        Capability capability,
        CorpusCase @case,
        Chain chain
    )
    {
        var last = chain.Steps[^1];
        var nullable =
            CorpusCells.Written(capability, @case, chain.Section) >= LanguageVersion.CSharp8;
        var fixedIds = chain
            .Steps.SelectMany(step => step.Migration.Fix.Fixes.Select(diagnostic => diagnostic.Id))
            .ToHashSet(StringComparer.Ordinal);
        ChainFinal[] finals = last.Excluded
            ? []
            :
            [
                .. SupportRange
                    .LanguageVersions.Where(version =>
                        version >= last.Version
                        && version <= SupportRange.MaximumLanguageVersion(compiler)
                    )
                    .Select(version =>
                        Final(
                            @case,
                            last.Migration.To.Id,
                            version,
                            chain.Runtime,
                            nullable,
                            fixedIds
                        )
                    ),
            ];
        var key =
            $"corpus:{compiler}:{capability.Id}/{@case.Name}/{@case.Label(chain.Section)}>{string.Join(">", chain.Steps.Select(step => step.Migration.To.Id))}@{last.Version}/{chain.Runtime}";
        return new Cell(
            key,
            @case,
            chain.Section,
            last.Version,
            chain.Runtime,
            new CellExpectation.Chain(chain.Steps, finals)
        )
        {
            Nullable = nullable,
        };
    }

    /// <summary>移行の出力を compile する一つの版での最後の形の期待</summary>
    /// <param name="case">case</param>
    /// <param name="formId">最後の形</param>
    /// <param name="version">言語の版</param>
    /// <param name="runtime">実行時</param>
    /// <param name="nullable">出発点の節が nullable の文脈を有効にするか</param>
    /// <param name="fixedIds">連鎖の段の code fix が直す診断の ID</param>
    /// <returns>連鎖が直した診断を出てよい診断から除いた期待</returns>
    private static ChainFinal Final(
        CorpusCase @case,
        string formId,
        LanguageVersion version,
        Runtime runtime,
        bool nullable,
        HashSet<string> fixedIds
    )
    {
        var final = CorpusCells.Semantics(
            @case,
            @case.SectionFor(formId, version),
            version,
            runtime,
            nullable
        );
        return new(
            version,
            final with
            {
                Allowed = final
                    .Allowed.Where(id => !fixedIds.Contains(id))
                    .ToHashSet(StringComparer.Ordinal),
            }
        );
    }
}
