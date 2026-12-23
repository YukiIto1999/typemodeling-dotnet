using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>前方互換のセルの作り方</summary>
internal static partial class CorpusCells
{
    private static void Place(
        Compiler compiler,
        Capability capability,
        CorpusCase @case,
        FormSection section,
        Dictionary<string, Cell> cells,
        List<string> errors
    )
    {
        var where = $"{capability.Id}/{@case.Name}/{@case.Label(section)}";
        var providing = capability.Bands.Where(band => Provided(band) == section.FormId).ToArray();
        if (section.Overrides && !providing.All(band => band.Provision is Provision.ByAlternative))
        {
            errors.Add(
                $"{where}: 節だけの期待は、全ての帯で参照と違う意味(ByAlternative)の形にだけ書ける"
            );
        }

        var nullable = Written(capability, @case, section) >= LanguageVersion.CSharp8;
        foreach (
            var (version, runtime) in ForwardPlaces(capability, @case, section)
                .Where(place => place.Version <= SupportRange.MaximumLanguageVersion(compiler))
        )
        {
            var cell = new Cell(
                $"corpus:{compiler}:{where}@{version}/{runtime}",
                @case,
                section,
                version,
                runtime,
                Semantics(@case, section, version, runtime, nullable)
            )
            {
                Nullable = nullable,
            };
            if (!cells.TryAdd(cell.Key, cell))
            {
                errors.Add($"{cell.Key}: 形を提供する帯と、形を試行に名指す帯が重なる");
            }
        }
    }

    /// <summary>節を前方互換で確かめる版と実行時</summary>
    /// <param name="capability">能力</param>
    /// <param name="case">case</param>
    /// <param name="section">節</param>
    /// <returns>節の版と形を提供する帯の最初の版の遅い方から C# 15 までの版と帯の最も古い実行時以上の実行時の組</returns>
    public static IEnumerable<(LanguageVersion Version, Runtime Runtime)> ForwardPlaces(
        Capability capability,
        CorpusCase @case,
        FormSection section
    )
    {
        var earliest = Later(section.From, @case.Requires);
        if (
            capability.RetiredForms.FirstOrDefault(retired =>
                retired.Migration.From.Id == section.FormId
            ) is
            { } retired
        )
        {
            return Places(
                Later(earliest, retired.Migration.From.Requires),
                SupportRange.LanguageVersions[^1],
                SupportRange.Runtimes
            );
        }

        return capability
            .Bands.Where(band => Provided(band) == section.FormId)
            .SelectMany(band =>
                Places(
                    Later(earliest, band.From),
                    SupportRange.LanguageVersions[^1],
                    [.. SupportRange.Runtimes.Where(runtime => runtime >= band.Runtimes.Min())]
                )
            )
            .Distinct();
    }

    /// <summary>
    /// 節を書いた版
    /// 前方互換で確かめる最も古い版
    /// </summary>
    /// <param name="capability">能力</param>
    /// <param name="case">case</param>
    /// <param name="section">節</param>
    /// <returns>
    /// 前方互換の版の最小
    /// 無いときの節の版
    /// </returns>
    public static LanguageVersion Written(
        Capability capability,
        CorpusCase @case,
        FormSection section
    ) =>
        ForwardPlaces(capability, @case, section)
            .Select(place => (LanguageVersion?)place.Version)
            .Min()
        ?? section.From;

    /// <summary>版と実行時で形の節に期待する意味</summary>
    /// <param name="case">case</param>
    /// <param name="section">
    /// 形の節
    /// null のときの case の共通の期待
    /// </param>
    /// <param name="version">言語の版</param>
    /// <param name="runtime">実行時</param>
    /// <param name="nullable">セルが nullable の文脈を有効にするか</param>
    /// <returns>case の期待と仕様のモデルから導いた出てよい診断</returns>
    public static CellExpectation.Semantics Semantics(
        CorpusCase @case,
        FormSection? section,
        LanguageVersion version,
        Runtime runtime,
        bool nullable
    ) =>
        new(
            @case.ExpectationsFor(section, nullable),
            @case.PrintsFor(section),
            UpgradeDiagnostics[new(version, runtime)]
        );
}
