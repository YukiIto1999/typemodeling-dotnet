using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>移行の連鎖のセルの作り方</summary>
/// <remarks>
/// 各節と実行時についての節を前方互換で最初に確かめる版から同じ実行時の C# 15 の形までの移行の辿り
/// 段ごとの後の形を提供する最初の版での code fix の適用
/// 最後の段の版から host のコンパイラが受け付ける最も新しい版までの各版での出力の再評価
/// case が名指す除外の移行に着いた段での連鎖の終わり
/// コンパイラが受け付けるものに限る版と受け付けない版の段の連鎖からの除外
/// </remarks>
internal static class CorpusChains
{
    /// <summary>case の移行の連鎖のセル</summary>
    /// <param name="compiler">host のコンパイラ</param>
    /// <param name="capability">能力</param>
    /// <param name="case">case</param>
    /// <param name="errors">case の書き誤りを足す先</param>
    /// <returns>セル</returns>
    public static IEnumerable<Cell> Plan(Compiler compiler, Capability capability, CorpusCase @case, List<string> errors)
    {
        var excluded = Excluded(capability, @case, errors);
        var chains = @case.Sections.SelectMany(section => Chains(capability, @case, section, excluded, errors)).ToArray();
        if (excluded is not null && !chains.Any(chain => chain.Steps[^1].Excluded))
        {
            errors.Add($"{capability.Id}/{@case.Name}: no-migration の除外「{@case.Exclusion}」の移行 {excluded.From.Id} → {excluded.To.Id} を辿る連鎖が無い");
        }

        return chains
            .Select(chain => chain with { Steps = [.. chain.Steps.Where(step => step.Version <= SupportRange.MaximumLanguageVersion(compiler))] })
            .Where(chain => chain.Steps.Count > 0)
            .Select(chain => Cell(compiler, capability, @case, chain));
    }

    /// <summary>形から実行時の C# 15 の形への移行の道</summary>
    /// <param name="capability">能力</param>
    /// <param name="formId">出発点の形</param>
    /// <param name="runtime">実行時</param>
    /// <returns>
    /// 実行時に現れる形だけを通る最も短い移行の列
    /// 出発点が C# 15 の形か C# 15 の形が無いときの空
    /// 移行で着かないときの null
    /// </returns>
    public static IReadOnlyList<Migration>? Path(Capability capability, string formId, Runtime runtime)
    {
        if (Specification.Cells.FormAt(capability, new(SupportRange.LanguageVersions[^1], runtime)) is not { } newest || newest.Id == formId)
        {
            return [];
        }

        var reachable = SupportRange
            .LanguageVersions.Select(version => Specification.Cells.FormAt(capability, new(version, runtime))?.Id)
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);
        var edges = CorpusCells.Migrations(capability).Where(migration => reachable.Contains(migration.To.Id)).ToLookup(migration => migration.From.Id, StringComparer.Ordinal);
        var previous = new Dictionary<string, Migration>(StringComparer.Ordinal);
        var pending = new Queue<string>([formId]);
        while (pending.TryDequeue(out var current))
        {
            foreach (var migration in edges[current].Where(migration => migration.To.Id != formId && previous.TryAdd(migration.To.Id, migration)))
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

    /// <summary>case の no-migration が名指す移行の除外</summary>
    /// <param name="capability">能力</param>
    /// <param name="case">case</param>
    /// <returns>
    /// 除外を宣言した移行
    /// case が名指さないか名指す除外が無いときの null
    /// </returns>
    public static Migration? ExcludedMigration(Capability capability, CorpusCase @case) =>
        @case.Exclusion is { } id ? CorpusCells.Migrations(capability).FirstOrDefault(migration => migration.Exclusions.Any(exclusion => exclusion.Id == id)) : null;

    private static Migration? Excluded(Capability capability, CorpusCase @case, List<string> errors)
    {
        var migration = ExcludedMigration(capability, @case);
        if (@case.Exclusion is not null && migration is null)
        {
            var declared = CorpusCells.Migrations(capability).SelectMany(candidate => candidate.Exclusions).Select(exclusion => exclusion.Id);
            errors.Add(
                $"{capability.Id}/{@case.Name}: no-migration の「{@case.Exclusion}」は能力の移行に宣言した除外でない。「//@ no-migration <除外の ID> [説明]」と書き、除外は仕様の移行の Exclusions に宣言する。宣言した除外: [{string.Join(", ", declared)}]"
            );
        }

        return migration;
    }

    private static IEnumerable<Chain> Chains(Capability capability, CorpusCase @case, FormSection section, Migration? excluded, List<string> errors)
    {
        var places = CorpusCells.ForwardPlaces(capability, @case, section).ToArray();
        foreach (var runtime in CorpusCells.RuntimesOf(capability, section.FormId))
        {
            var where = $"{capability.Id}/{@case.Name}/{@case.Label(section)}/{runtime}";
            if (places.Where(place => place.Runtime == runtime).Select(place => (LanguageVersion?)place.Version).Min() is not { } start)
            {
                continue;
            }

            if (Path(capability, section.FormId, runtime) is not { } path)
            {
                errors.Add($"{where}: C# 15 の形へ移行で着かない");
            }
            else if (Walk(capability, runtime, start, path, excluded, where, errors) is { Count: > 0 } steps)
            {
                yield return new(section, runtime, steps);
            }
        }
    }

    private static List<ChainStep>? Walk(Capability capability, Runtime runtime, LanguageVersion start, IReadOnlyList<Migration> path, Migration? excluded, string where, List<string> errors)
    {
        var version = start;
        var steps = new List<ChainStep>();
        foreach (var migration in path)
        {
            var next = SupportRange
                .LanguageVersions.Where(candidate => candidate >= version && Specification.Cells.FormAt(capability, new(candidate, runtime))?.Id == migration.To.Id)
                .Select(candidate => (LanguageVersion?)candidate)
                .FirstOrDefault();
            if (next is null)
            {
                errors.Add($"{where}: {migration.To.Id} を提供する版が {version} 以降に無い");
                return null;
            }

            version = next.Value;
            steps.Add(new(migration, version, ReferenceEquals(migration, excluded)));
            if (steps[^1].Excluded)
            {
                break;
            }
        }

        return steps;
    }

    private static Cell Cell(Compiler compiler, Capability capability, CorpusCase @case, Chain chain)
    {
        var last = chain.Steps[^1];
        var nullable = CorpusCells.Written(capability, @case, chain.Section) >= LanguageVersion.CSharp8;
        var fixedIds = chain.Steps.SelectMany(step => step.Migration.Fix.Fixes.Select(diagnostic => diagnostic.Id)).ToHashSet(StringComparer.Ordinal);
        ChainFinal[] finals = last.Excluded
            ? []
            :
            [
                .. SupportRange
                    .LanguageVersions.Where(version => version >= last.Version && version <= SupportRange.MaximumLanguageVersion(compiler))
                    .Select(version => Final(@case, last.Migration.To.Id, version, chain.Runtime, nullable, fixedIds)),
            ];
        var key =
            $"corpus:{compiler}:{capability.Id}/{@case.Name}/{@case.Label(chain.Section)}>{string.Join(">", chain.Steps.Select(step => step.Migration.To.Id))}@{last.Version}/{chain.Runtime}";
        return new Cell(key, @case, chain.Section, last.Version, chain.Runtime, new CellExpectation.Chain(chain.Steps, finals)) { Nullable = nullable };
    }

    /// <summary>移行の出力を compile する一つの版での最後の形の期待</summary>
    /// <param name="case">case</param>
    /// <param name="formId">最後の形</param>
    /// <param name="version">言語の版</param>
    /// <param name="runtime">実行時</param>
    /// <param name="nullable">出発点の節が nullable の文脈を有効にするか</param>
    /// <param name="fixedIds">連鎖の段の code fix が直す診断の ID</param>
    /// <returns>連鎖が直した診断を出てよい診断から除いた期待</returns>
    private static ChainFinal Final(CorpusCase @case, string formId, LanguageVersion version, Runtime runtime, bool nullable, HashSet<string> fixedIds)
    {
        var final = CorpusCells.Semantics(@case, @case.SectionFor(formId, version), version, runtime, nullable);
        return new(version, final with { Allowed = final.Allowed.Where(id => !fixedIds.Contains(id)).ToHashSet(StringComparer.Ordinal) });
    }

    private sealed record Chain(FormSection Section, Runtime Runtime, IReadOnlyList<ChainStep> Steps);
}
