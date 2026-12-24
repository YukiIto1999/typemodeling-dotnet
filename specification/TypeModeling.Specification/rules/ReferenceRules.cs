namespace TypeModeling.Specification;

/// <summary>診断・code fix・参照の節が一覧と一致し余りも欠けも無いことの規則</summary>
public static class ReferenceRules
{
    /// <summary>能力が使う診断が一覧にあること
    /// 一覧の廃止していない診断を能力が使うこと
    /// 廃止した診断を使わないこと</summary>
    /// <param name="model">仕様</param>
    /// <returns>違反</returns>
    public static IEnumerable<Violation> DiagnosticsAreKnownAndUsed(SpecificationModel model)
    {
        var used = model
            .Capabilities.SelectMany(entry => DiagnosticsUsedBy(entry.Value))
            .ToHashSet();
        var listed = model.Diagnostics.Select(entry => entry.Value).ToHashSet();
        foreach (var unknown in used.Except(listed))
        {
            yield return new(
                nameof(DiagnosticsAreKnownAndUsed),
                unknown.Id,
                "能力が使う診断が一覧に無い"
            );
        }

        foreach (var diagnostic in listed)
        {
            var removed = diagnostic.Lifecycle is Lifecycle.Removed;
            if (removed == used.Contains(diagnostic))
            {
                yield return new(
                    nameof(DiagnosticsAreKnownAndUsed),
                    diagnostic.Id,
                    removed ? "廃止した診断を能力が使う" : "どの能力も使わない診断が一覧にある"
                );
            }
        }
    }

    /// <summary>能力が使う code fix が一覧にあること
    /// 一覧の code fix を能力が使うこと
    /// どれも一覧の診断を一つ以上直すこと</summary>
    /// <param name="model">仕様</param>
    /// <returns>違反</returns>
    public static IEnumerable<Violation> CodeFixesAreKnownAndUsed(SpecificationModel model)
    {
        var used = model.Capabilities.SelectMany(entry => CodeFixesUsedBy(entry.Value)).ToHashSet();
        var listed = model.CodeFixes.Select(entry => entry.Value).ToHashSet();
        var diagnostics = model.Diagnostics.Select(entry => entry.Value).ToHashSet();
        foreach (var fix in used.Union(listed))
        {
            var problem = (used.Contains(fix), listed.Contains(fix)) switch
            {
                (false, _) => "どの能力も使わない code fix が一覧にある",
                (_, false) => "能力が使う code fix が一覧に無い",
                _ when fix.Fixes.Count == 0 || !fix.Fixes.All(diagnostics.Contains) =>
                    "直す診断が無いか一覧に無い",
                _ => null,
            };
            if (problem is not null)
            {
                yield return new(nameof(CodeFixesAreKnownAndUsed), fix.Id, problem);
            }
        }
    }

    /// <summary>能力と除外が挙げる節の一覧にある文書の節の一覧への所属</summary>
    /// <param name="model">仕様</param>
    /// <returns>違反</returns>
    public static IEnumerable<Violation> SectionReferencesResolve(SpecificationModel model)
    {
        var references = model
            .Capabilities.SelectMany(entry =>
                entry.Value.References.Select(section =>
                    (Subject: entry.Value.Id, Section: section)
                )
            )
            .Concat(
                model.Exclusions.Select(exclusion => (Subject: "Exclusions", exclusion.Section))
            );
        foreach (var (subject, section) in references)
        {
            if (
                !model.Sections.TryGetValue(section.Source, out var list)
                || list?.Anchors.Contains(section.Anchor) != true
            )
            {
                yield return new(
                    nameof(SectionReferencesResolve),
                    subject,
                    $"節 {section.Source.Id}#{section.Anchor} が節の一覧に無い"
                );
            }
        }
    }

    /// <summary>
    /// 文書ごとの取得した場所と版を添えた anchor の重ならない空でない節の一覧
    /// 全ての節の能力への写しか理由付きの除外のどちらか一方
    /// 除外の重ならないこと
    /// </summary>
    /// <param name="model">仕様</param>
    /// <returns>違反</returns>
    public static IEnumerable<Violation> SectionsAreMappedOrExcluded(SpecificationModel model)
    {
        var mapped = model.Capabilities.SelectMany(entry => entry.Value.References).ToHashSet();
        var excluded = model.Exclusions.ToLookup(exclusion => exclusion.Section);
        foreach (var (source, list) in model.Sections)
        {
            var anchors = list?.Anchors ?? [];
            if (
                list?.Location is null
                || CompletenessRules.Blank(list.Revision ?? "")
                || anchors.Count == 0
                || anchors.Distinct().Count() != anchors.Count
            )
            {
                yield return new(
                    nameof(SectionsAreMappedOrExcluded),
                    source.Id,
                    "節の一覧が無いか、空か、anchor が重なるか、取得した場所と版が無い"
                );
            }

            foreach (var section in anchors.Select(anchor => new SectionRef(source, anchor)))
            {
                var exclusions = excluded[section].ToArray();
                var problem = (mapped.Contains(section), exclusions.Length) switch
                {
                    (false, 0) => "能力にも除外にも無い",
                    (true, > 0) => "能力に写り、除外にもある",
                    (_, > 1) => "除外が重なる",
                    (false, 1) when CompletenessRules.Blank(exclusions[0].Reason) =>
                        "除外の理由が無い",
                    _ => null,
                };
                if (problem is not null)
                {
                    yield return new(
                        nameof(SectionsAreMappedOrExcluded),
                        $"{source.Id}#{section.Anchor}",
                        problem
                    );
                }
            }
        }
    }

    private static IEnumerable<DiagnosticSpec> DiagnosticsUsedBy(Capability capability) =>
        capability
            .Bands.SelectMany(band => DiagnosticsUsedBy(band.Provision))
            .Concat(capability.RetiredForms.Select(retired => retired.Diagnostic))
            .Concat(CodeFixesUsedBy(capability).SelectMany(fix => fix.Fixes));

    private static IEnumerable<DiagnosticSpec> DiagnosticsUsedBy(Provision provision) =>
        provision switch
        {
            Provision.ByLibrary library => library.EnforcedBy,
            Provision.ByAlternative alternative => alternative.EnforcedBy,
            Provision.Impossible { Detection: Detection.ReportedBy reported } =>
            [
                reported.Diagnostic,
            ],
            Provision.ByLanguage
            or Provision.Impossible
            {
                Detection: Detection.Unwritable or Detection.RejectedByCompiler
            } => [],
        };

    private static IEnumerable<CodeFixSpec> CodeFixesUsedBy(Capability capability) =>
        capability
            .Migrations.Concat(capability.RetiredForms.Select(retired => retired.Migration))
            .Select(migration => migration.Fix)
            .Concat(capability.CodeFixes);
}
