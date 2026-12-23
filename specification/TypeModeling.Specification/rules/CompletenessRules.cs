namespace TypeModeling.Specification;

/// <summary>仕様の規則への違反</summary>
/// <param name="Rule">破った規則</param>
/// <param name="Subject">違反した要素</param>
/// <param name="Detail">違反の内容</param>
public sealed record Violation(string Rule, string Subject, string Detail);

/// <summary>仕様に抜け漏れと矛盾が無いことの規則</summary>
/// <remarks>規則の入力: 仕様の全体
/// 規則の出力: 違反の全て
/// 仕様の完成の条件: 違反が無いこと</remarks>
public static class CompletenessRules
{
    /// <summary>全ての規則</summary>
    public static IReadOnlyList<Func<SpecificationModel, IEnumerable<Violation>>> All { get; } =
    [
        CatalogIsPopulated,
        IdentifiersFollowTheirPlace,
        IdentifiersAreUnique,
        BandRules.BandsLieInsideTheSupportRange,
        BandRules.BandsPartitionTheSupportRange,
        BandRules.FormsAreWritableWhereTheirBandStarts,
        BandRules.FormsStayValidAtLaterVersions,
        DeviationsExplainThemselves,
        MigrationRules.FormChangesHaveMigrations,
        MigrationRules.FormsReachTheNewestForm,
        MigrationRules.MigrationsConnectKnownForms,
        MigrationRules.ExclusionsExplainThemselves,
        ReferenceRules.DiagnosticsAreKnownAndUsed,
        ReferenceRules.CodeFixesAreKnownAndUsed,
        ReferenceRules.SectionReferencesResolve,
        ReferenceRules.SectionsAreMappedOrExcluded,
        PlannedFormsLieBeyondTheSupportRange,
        CapabilitiesNameTheirVerification,
    ];

    /// <summary>全ての規則の違反</summary>
    /// <param name="model">仕様</param>
    /// <returns>違反の一覧</returns>
    public static IReadOnlyList<Violation> Check(SpecificationModel model) => [.. All.SelectMany(rule => rule(model))];

    /// <summary>能力・診断・参照の文書が一つ以上あること</summary>
    /// <param name="model">仕様</param>
    /// <returns>違反</returns>
    public static IEnumerable<Violation> CatalogIsPopulated(SpecificationModel model)
    {
        if (model.Capabilities.Count == 0)
        {
            yield return new(nameof(CatalogIsPopulated), "Capabilities", "能力が一つも無い");
        }

        if (model.Diagnostics.Count == 0)
        {
            yield return new(nameof(CatalogIsPopulated), "Diagnostics", "診断が一つも無い");
        }

        if (model.Sources.Count == 0)
        {
            yield return new(nameof(CatalogIsPopulated), "Sources", "参照の文書が一つも無い");
        }
    }

    /// <summary>能力の置き場は群ごとの {Group}Capabilities で ID は {Group}.{field の名前}
    /// 診断の ID は TYPMOD と 3 桁の数字</summary>
    /// <param name="model">仕様</param>
    /// <returns>違反</returns>
    public static IEnumerable<Violation> IdentifiersFollowTheirPlace(SpecificationModel model)
    {
        foreach (var (holder, field, capability) in model.Capabilities)
        {
            if (holder != $"{capability.Group}Capabilities" || capability.Id != $"{capability.Group}.{field}")
            {
                yield return new(
                    nameof(IdentifiersFollowTheirPlace),
                    capability.Id,
                    $"{holder}.{field} に置いた群 {capability.Group} の能力の ID は {capability.Group}.{field} で、置き場は {capability.Group}Capabilities"
                );
            }
        }

        var misnamed = model
            .Diagnostics.Select(entry => entry.Value.Id)
            .Where(id => id.Length != 9 || !id.StartsWith("TYPMOD", StringComparison.Ordinal) || !id[6..].All(char.IsAsciiDigit));
        foreach (var id in misnamed)
        {
            yield return new(nameof(IdentifiersFollowTheirPlace), id, "診断の ID は TYPMOD と 3 桁の数字");
        }
    }

    /// <summary>能力・診断・code fix・文書の ID と能力の中の形の ID の重ならないこと</summary>
    /// <param name="model">仕様</param>
    /// <returns>違反</returns>
    public static IEnumerable<Violation> IdentifiersAreUnique(SpecificationModel model)
    {
        var groups = new[]
        {
            ("能力", model.Capabilities.Select(entry => entry.Value.Id)),
            ("診断", model.Diagnostics.Select(entry => entry.Value.Id)),
            ("code fix", model.CodeFixes.Select(entry => entry.Value.Id)),
            ("文書", model.Sources.Select(entry => entry.Value.Id)),
        };
        foreach (var (kind, ids) in groups)
        {
            foreach (var duplicate in ids.GroupBy(id => id).Where(group => group.Count() > 1))
            {
                yield return new(nameof(IdentifiersAreUnique), duplicate.Key, $"{kind}の ID が重なる");
            }
        }

        foreach (var capability in model.Capabilities.Select(entry => entry.Value))
        {
            var clashing = Forms.Of(capability).GroupBy(form => form.Id).Where(group => group.Distinct().Count() > 1);
            foreach (var clash in clashing)
            {
                yield return new(nameof(IdentifiersAreUnique), capability.Id, $"形の ID {clash.Key} が違う形に重なる");
            }
        }
    }

    /// <summary>参照の意味からの差・提供できない理由・意味の一文・ライブラリ独自の理由の空でないこと</summary>
    /// <param name="model">仕様</param>
    /// <returns>違反</returns>
    public static IEnumerable<Violation> DeviationsExplainThemselves(SpecificationModel model)
    {
        foreach (var capability in model.Capabilities.Select(entry => entry.Value))
        {
            foreach (var missing in MissingExplanations(capability))
            {
                yield return new(nameof(DeviationsExplainThemselves), capability.Id, missing);
            }
        }
    }

    private static IEnumerable<string> MissingExplanations(Capability capability)
    {
        if (string.IsNullOrWhiteSpace(capability.Semantics))
        {
            yield return "意味の一文が無い";
        }

        if (capability.References.Count == 0 == string.IsNullOrWhiteSpace(capability.LibraryRationale))
        {
            yield return "参照の節か、ライブラリ独自の理由の、どちらか一方だけを書く";
        }

        foreach (var band in capability.Bands)
        {
            var missing = band.Provision switch
            {
                Provision.ByAlternative alternative when Blank(alternative.Difference) || Blank(alternative.Reason) => "代わりの形の差か理由が無い",
                Provision.Impossible impossible when Blank(impossible.Reason) => "提供できない理由が無い",
                Provision.Impossible { Detection: Detection.Unwritable unwritable } when Blank(unwritable.Explanation) => "書く形が無いことの説明が無い",
                Provision.Impossible { Detection: Detection.RejectedByCompiler rejected }
                    when rejected.DiagnosticIds.Count == 0 || !rejected.DiagnosticIds.All(IsCompilerDiagnosticId) =>
                    $"コンパイラの診断の ID [{string.Join(", ", rejected.DiagnosticIds)}] が無いか、CS と 4 桁の数字でないものがある",
                Provision.ByLanguage or Provision.ByLibrary or Provision.ByAlternative
                    or Provision.Impossible { Detection: Detection.Unwritable or Detection.RejectedByCompiler or Detection.ReportedBy } => null,
            };
            if (missing is not null)
            {
                yield return $"{band.From}〜{band.To}: {missing}";
            }
        }
    }

    /// <summary>予定の形が対応の範囲より後の版にありその版で書ける形で確度を書くこと</summary>
    /// <param name="model">仕様</param>
    /// <returns>違反</returns>
    public static IEnumerable<Violation> PlannedFormsLieBeyondTheSupportRange(SpecificationModel model)
    {
        foreach (var capability in model.Capabilities.Select(entry => entry.Value))
        {
            if (capability.Planned is { } planned && (planned.Version <= SupportRange.LanguageVersions[^1] || planned.Form.Requires != planned.Version || Blank(planned.Status)))
            {
                yield return new(nameof(PlannedFormsLieBeyondTheSupportRange), capability.Id, $"予定の形 {planned.Form.Id} の版 {planned.Version} が範囲の後でないか、形の版と違うか、確度が無い");
            }
        }
    }

    /// <summary>全ての能力が確かめる検査を一つ以上重ねずに挙げること</summary>
    /// <param name="model">仕様</param>
    /// <returns>違反</returns>
    public static IEnumerable<Violation> CapabilitiesNameTheirVerification(SpecificationModel model) =>
        model
            .Capabilities.Select(entry => entry.Value)
            .Where(capability => capability.Verifications.Count == 0 || capability.Verifications.Distinct().Count() != capability.Verifications.Count)
            .Select(capability => new Violation(nameof(CapabilitiesNameTheirVerification), capability.Id, "検査の種類が無いか重なる"));

    internal static bool Blank(string text) => string.IsNullOrWhiteSpace(text);

    private static bool IsCompilerDiagnosticId(string id) =>
        id.Length == 6 && id.StartsWith("CS", StringComparison.Ordinal) && id[2..].All(char.IsAsciiDigit);
}

/// <summary>能力が持つ形</summary>
internal static class Forms
{
    /// <summary>帯・提供できない帯で書こうとした形・移行・撤去した形・予定に現れる全ての形</summary>
    /// <param name="capability">能力</param>
    /// <returns>形の列(重なりも含む列)</returns>
    public static IEnumerable<Form> Of(Capability capability) =>
        capability
            .Bands.Select(band => FormOf(band.Provision) ?? AttemptedIn(band.Provision))
            .OfType<Form>()
            .Concat(capability.Migrations.SelectMany(migration => new[] { migration.From, migration.To }))
            .Concat(capability.RetiredForms.SelectMany(retired => new[] { retired.Migration.From, retired.Migration.To }))
            .Concat(capability.Planned is { } planned ? [planned.Form] : []);

    /// <summary>提供の仕方が持つ形
    /// 提供できないときの null</summary>
    /// <param name="provision">提供の仕方</param>
    /// <returns>形</returns>
    public static Form? FormOf(Provision provision) =>
        provision switch
        {
            Provision.ByLanguage language => language.Form,
            Provision.ByLibrary library => library.Form,
            Provision.ByAlternative alternative => alternative.Form,
            Provision.Impossible => null,
        };

    /// <summary>提供できない帯で利用者が書こうとした形
    /// 書く形が無いときか提供できるときの null</summary>
    /// <param name="provision">提供の仕方</param>
    /// <returns>形</returns>
    public static Form? AttemptedIn(Provision provision) =>
        provision switch
        {
            Provision.Impossible { Detection: Detection.RejectedByCompiler rejected } => rejected.Attempted,
            Provision.Impossible { Detection: Detection.ReportedBy reported } => reported.Attempted,
            Provision.ByLanguage or Provision.ByLibrary or Provision.ByAlternative
                or Provision.Impossible { Detection: Detection.Unwritable } => null,
        };
}
