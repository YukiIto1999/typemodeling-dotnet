using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>提供できない帯の検出のセルの作り方</summary>
internal static partial class CorpusCells
{
    private static void Detect(
        Compiler compiler,
        Capability capability,
        CorpusCase @case,
        string formId,
        Dictionary<string, Cell> cells,
        List<string> errors
    )
    {
        var where = $"{capability.Id}/{@case.Name}";
        var providing = capability.Bands.Where(band => Provided(band) == formId).ToArray();
        var attempting = capability
            .Bands.Where(band => Attempted(band).Form?.Id == formId)
            .ToArray();
        if (providing.Length + attempting.Length == 0 && !IsRetired(capability, formId))
        {
            errors.Add($"{where}/{formId}: 能力の帯が提供も試行もしない形");
            return;
        }

        errors.AddRange(
            providing
                .SelectMany(band =>
                    SupportRange.LanguageVersions.Where(version =>
                        band.From <= version && version >= @case.Requires
                    )
                )
                .Distinct()
                .Where(version => @case.SectionFor(formId, version) is null)
                .Select(version =>
                    $"{where}/{formId}@{version}: この版で使う節が無い。from を下げるか requires を上げる"
                )
        );

        var attempts = attempting.SelectMany(band =>
            Places(band.From, band.To, band.Runtimes)
                .Select(place =>
                    (place.Version, place.Runtime, Expected: Attempted(band).Expected!)
                )
        );
        foreach (
            var (version, runtime, expected) in attempts.Where(place =>
                place.Version <= SupportRange.MaximumLanguageVersion(compiler)
                && place.Version >= @case.Requires
            )
        )
        {
            if (@case.SectionFor(formId, version) is not { } section)
            {
                errors.Add(
                    $"{where}/{formId}@{version}: この版で使う節が無い。from を下げるか requires を上げる"
                );
                continue;
            }

            var cell = new Cell(
                $"corpus:{compiler}:{where}/{@case.Label(section)}@{version}/{runtime}",
                @case,
                section,
                version,
                runtime,
                expected
            );
            if (!cells.TryAdd(cell.Key, cell))
            {
                errors.Add($"{cell.Key}: 形を提供する帯と、形を試行に名指す帯が重なる");
            }
        }
    }
}
