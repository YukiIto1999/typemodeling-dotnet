using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>C# 15 の形への移行の道の探索</summary>
internal static partial class CorpusChains
{
    /// <summary>形から実行時の C# 15 の形への移行の道</summary>
    /// <param name="capability">能力</param>
    /// <param name="formId">出発点の形</param>
    /// <param name="runtime">実行時</param>
    /// <returns>
    /// 実行時に現れる形だけを通る最も短い移行の列
    /// 出発点が C# 15 の形か C# 15 の形が無いときの空
    /// 移行で着かないときの null
    /// </returns>
    public static IReadOnlyList<Migration>? Path(
        Capability capability,
        string formId,
        Runtime runtime
    )
    {
        if (
            Specification.Cells.FormAt(capability, new(SupportRange.LanguageVersions[^1], runtime))
                is not { } newest
            || newest.Id == formId
        )
        {
            return [];
        }

        var reachable = SupportRange
            .LanguageVersions.Select(version =>
                Specification.Cells.FormAt(capability, new(version, runtime))?.Id
            )
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);
        var edges = CorpusCells
            .Migrations(capability)
            .Where(migration => reachable.Contains(migration.To.Id))
            .ToLookup(migration => migration.From.Id, StringComparer.Ordinal);
        var previous = new Dictionary<string, Migration>(StringComparer.Ordinal);
        var pending = new Queue<string>([formId]);
        while (pending.TryDequeue(out var current))
        {
            foreach (
                var migration in edges[current]
                    .Where(migration =>
                        migration.To.Id != formId && previous.TryAdd(migration.To.Id, migration)
                    )
            )
            {
                pending.Enqueue(migration.To.Id);
            }
        }

        if (!previous.ContainsKey(newest.Id))
        {
            return null;
        }

        var path = new List<Migration>();
        for (var form = newest.Id; form != formId; form = previous[form].From.Id)
        {
            path.Insert(0, previous[form]);
        }

        return path;
    }
}
