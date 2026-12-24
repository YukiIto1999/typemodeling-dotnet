namespace TypeModeling.Specification;

/// <summary>形が変わる所に移行がありどの形からも C# 15 の形へ移れることの規則</summary>
public static class MigrationRules
{
    /// <summary>言語の版か実行時を一つ上げて形が変わる所の前の形から後の形への移行</summary>
    /// <param name="model">仕様</param>
    /// <returns>違反</returns>
    public static IEnumerable<Violation> FormChangesHaveMigrations(SpecificationModel model) =>
        from capability in model.Capabilities.Select(entry => entry.Value)
        from upgrade in Cells.Upgrades
        let before = Cells.FormAt(capability, upgrade.Before)
        let after = Cells.FormAt(capability, upgrade.After)
        where before is not null && after is not null && before.Id != after.Id
        where
            !capability.Migrations.Any(migration =>
                migration.From.Id == before.Id && migration.To.Id == after.Id
            )
        select new Violation(
            nameof(FormChangesHaveMigrations),
            capability.Id,
            $"{upgrade.Before} の形 {before.Id} から {upgrade.After} の形 {after.Id} への移行が無い"
        );

    /// <summary>帯の形と撤去した形の移行を辿った同じ実行時の C# 15 の形への到着</summary>
    /// <param name="model">仕様</param>
    /// <returns>違反</returns>
    public static IEnumerable<Violation> FormsReachTheNewestForm(SpecificationModel model) =>
        from capability in model.Capabilities.Select(entry => entry.Value)
        from runtime in SupportRange.Runtimes
        let newest = Cells.FormAt(capability, new Cell(SupportRange.LanguageVersions[^1], runtime))
        where newest is not null
        from form in FormsUsedOn(capability, runtime)
        where !Reachable(capability, form).Contains(newest.Id)
        select new Violation(
            nameof(FormsReachTheNewestForm),
            capability.Id,
            $"{runtime} の形 {form.Id} から C# 15 の形 {newest.Id} へ移行で着かない"
        );

    /// <summary>
    /// 移行が帯の形か撤去した形を結び自分自身へ移らず重ならないこと
    /// 撤去した形が帯に現れないこと
    /// その診断の既定の Error
    /// その移行の code fix がその診断を直すこと
    /// </summary>
    /// <param name="model">仕様</param>
    /// <returns>違反</returns>
    public static IEnumerable<Violation> MigrationsConnectKnownForms(SpecificationModel model) =>
        model.Capabilities.Select(entry => entry.Value).SelectMany(BrokenMigrations);

    /// <summary>移行の除外の能力の中で一意の空白を含まない名前と書き換えない理由</summary>
    /// <param name="model">仕様</param>
    /// <returns>違反</returns>
    public static IEnumerable<Violation> ExclusionsExplainThemselves(SpecificationModel model) =>
        model.Capabilities.Select(entry => entry.Value).SelectMany(UnexplainedExclusions);

    private static IEnumerable<Violation> UnexplainedExclusions(Capability capability)
    {
        var exclusions = capability
            .Migrations.Concat(capability.RetiredForms.Select(retired => retired.Migration))
            .SelectMany(migration =>
                migration.Exclusions.Select(exclusion =>
                    (Migration: migration, Exclusion: exclusion)
                )
            )
            .ToArray();
        foreach (
            var (migration, exclusion) in exclusions.Where(entry =>
                CompletenessRules.Blank(entry.Exclusion.Id)
                || entry.Exclusion.Id.Any(char.IsWhiteSpace)
                || CompletenessRules.Blank(entry.Exclusion.Reason)
            )
        )
        {
            yield return new(
                nameof(ExclusionsExplainThemselves),
                capability.Id,
                $"移行 {migration.From.Id} → {migration.To.Id} の除外「{exclusion.Id}」の名前が空か空白を含むか、理由が無い"
            );
        }

        foreach (
            var id in exclusions
                .GroupBy(entry => entry.Exclusion.Id, StringComparer.Ordinal)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key)
        )
        {
            yield return new(
                nameof(ExclusionsExplainThemselves),
                capability.Id,
                $"移行の除外「{id}」が重なる"
            );
        }
    }

    private static IEnumerable<Violation> BrokenMigrations(Capability capability)
    {
        var bandForms = capability
            .Bands.Select(band => Forms.FormOf(band.Provision))
            .OfType<Form>()
            .Select(form => form.Id)
            .ToHashSet();
        var retiredForms = capability
            .RetiredForms.Select(retired => retired.Migration.From.Id)
            .ToHashSet();
        var known = bandForms.Union(retiredForms).ToHashSet();
        var migrations = capability
            .Migrations.Concat(capability.RetiredForms.Select(retired => retired.Migration))
            .ToArray();

        foreach (
            var migration in migrations.Where(migration =>
                !known.Contains(migration.From.Id)
                || !bandForms.Contains(migration.To.Id)
                || migration.From.Id == migration.To.Id
            )
        )
        {
            yield return Broken(
                capability,
                $"移行 {migration.From.Id} → {migration.To.Id} が帯の形か撤去した形を結ばない"
            );
        }

        var duplicates = migrations
            .GroupBy(migration => (From: migration.From.Id, To: migration.To.Id))
            .Where(group => group.Count() > 1)
            .Select(group => group.Key);
        foreach (var (from, to) in duplicates)
        {
            yield return Broken(capability, $"移行 {from} → {to} が重なる");
        }

        var malformed = capability.RetiredForms.Where(retired =>
            bandForms.Contains(retired.Migration.From.Id)
            || CompletenessRules.Blank(retired.Removed)
            || retired.Diagnostic.DefaultLevel != DiagnosticLevel.Error
            || !retired.Migration.Fix.Fixes.Contains(retired.Diagnostic)
        );
        foreach (var retired in malformed)
        {
            yield return Broken(
                capability,
                $"撤去した形 {retired.Migration.From.Id} が帯に現れるか、撤去の版が無いか、診断が Error でないか、code fix が診断を直さない"
            );
        }
    }

    private static IEnumerable<Form> FormsUsedOn(Capability capability, Runtime runtime) =>
        capability
            .Bands.Where(band => band.Runtimes.Contains(runtime))
            .Select(band => Forms.FormOf(band.Provision))
            .OfType<Form>()
            .Concat(capability.RetiredForms.Select(retired => retired.Migration.From))
            .DistinctBy(form => form.Id);

    private static HashSet<string> Reachable(Capability capability, Form start)
    {
        var edges = capability
            .Migrations.Concat(capability.RetiredForms.Select(retired => retired.Migration))
            .ToLookup(migration => migration.From.Id, migration => migration.To.Id);
        var reached = new HashSet<string> { start.Id };
        var pending = new Queue<string>(reached);
        while (pending.TryDequeue(out var current))
        {
            foreach (var next in edges[current].Where(reached.Add))
            {
                pending.Enqueue(next);
            }
        }

        return reached;
    }

    private static Violation Broken(Capability capability, string detail) =>
        new(nameof(MigrationsConnectKnownForms), capability.Id, detail);
}
