namespace TypeModeling.Specification;

/// <summary>帯が対応の範囲を覆い形が範囲の中で書けて版を上げても壊れないことの規則</summary>
public static class BandRules
{
    /// <summary>帯の端の対応する言語の版での From ≦ To
    /// 実行時の対応する実行時を重ねない一つ以上の列挙</summary>
    /// <param name="model">仕様</param>
    /// <returns>違反</returns>
    public static IEnumerable<Violation> BandsLieInsideTheSupportRange(SpecificationModel model) =>
        from capability in model.Capabilities.Select(entry => entry.Value)
        from band in capability.Bands
        where
            !SupportRange.LanguageVersions.Contains(band.From)
            || !SupportRange.LanguageVersions.Contains(band.To)
            || band.From > band.To
            || band.Runtimes.Count == 0
            || band.Runtimes.Distinct().Count() != band.Runtimes.Count
            || band.Runtimes.Except(SupportRange.Runtimes).Any()
        select new Violation(
            nameof(BandsLieInsideTheSupportRange),
            capability.Id,
            $"帯 {band.From}〜{band.To} が対応の範囲の外にある"
        );

    /// <summary>言語の版と実行時の全ての組をちょうど一つの帯が覆うこと</summary>
    /// <param name="model">仕様</param>
    /// <returns>違反</returns>
    public static IEnumerable<Violation> BandsPartitionTheSupportRange(SpecificationModel model) =>
        from capability in model.Capabilities.Select(entry => entry.Value)
        from cell in Cells.All
        let count = capability.Bands.Count(band => band.Covers(cell.Version, cell.Runtime))
        where count != 1
        select new Violation(
            nameof(BandsPartitionTheSupportRange),
            capability.Id,
            $"{cell} を覆う帯が {count} 個ある"
        );

    /// <summary>帯の形が帯の最初の言語の版で書けること</summary>
    /// <param name="model">仕様</param>
    /// <returns>違反</returns>
    public static IEnumerable<Violation> FormsAreWritableWhereTheirBandStarts(
        SpecificationModel model
    ) =>
        from capability in model.Capabilities.Select(entry => entry.Value)
        from band in capability.Bands
        let form = Forms.FormOf(band.Provision)
        where form is not null && form.Requires > band.From
        select new Violation(
            nameof(FormsAreWritableWhereTheirBandStarts),
            capability.Id,
            $"形 {form.Id} は {form.Requires} から書けるが、帯は {band.From} から始まる"
        );

    /// <summary>形のある組から言語の版か実行時を一つ上げた組が提供できない帯にならないこと</summary>
    /// <remarks>上げた組の形が違うときの移行の要求元: <see cref="MigrationRules.FormChangesHaveMigrations"/></remarks>
    /// <param name="model">仕様</param>
    /// <returns>違反</returns>
    public static IEnumerable<Violation> FormsStayValidAtLaterVersions(SpecificationModel model) =>
        from capability in model.Capabilities.Select(entry => entry.Value)
        from upgrade in Cells.Upgrades
        let before = Cells.FormAt(capability, upgrade.Before)
        where
            before is not null
            && Cells.ProvisionAt(capability, upgrade.After) is Provision.Impossible
        select new Violation(
            nameof(FormsStayValidAtLaterVersions),
            capability.Id,
            $"{upgrade.Before} の形 {before.Id} が {upgrade.After} で提供できなくなる"
        );
}

/// <summary>言語の版と実行時の組</summary>
/// <param name="Version">言語の版</param>
/// <param name="Runtime">実行時</param>
public readonly record struct Cell(LanguageVersion Version, Runtime Runtime)
{
    /// <inheritdoc/>
    public override string ToString() => $"{Version}/{Runtime}";
}

/// <summary>組から言語の版か実行時を一つ上げた組への段差</summary>
/// <param name="Before">上げる前の組</param>
/// <param name="After">上げた後の組</param>
public readonly record struct Upgrade(Cell Before, Cell After);

/// <summary>対応の範囲の組と能力の組ごとの提供</summary>
public static class Cells
{
    /// <summary>対応の範囲の全ての組</summary>
    public static IReadOnlyList<Cell> All { get; } =
    [
        .. from version in SupportRange.LanguageVersions
        from runtime in SupportRange.Runtimes
        select new Cell(version, runtime),
    ];

    /// <summary>言語の版か実行時の一方を範囲の中で一つ上げる全ての段差</summary>
    public static IReadOnlyList<Upgrade> Upgrades { get; } =
    [.. from cell in All from after in Next(cell) select new Upgrade(cell, after)];

    /// <summary>組を覆う帯の提供
    /// 覆う帯がちょうど一つでないときの null</summary>
    /// <param name="capability">能力</param>
    /// <param name="cell">組</param>
    /// <returns>提供の仕方</returns>
    public static Provision? ProvisionAt(Capability capability, Cell cell)
    {
        var bands = capability
            .Bands.Where(band => band.Covers(cell.Version, cell.Runtime))
            .Take(2)
            .ToArray();
        return bands.Length == 1 ? bands[0].Provision : null;
    }

    /// <summary>組で利用者が書く形
    /// 提供できないときか覆う帯がちょうど一つでないときの null</summary>
    /// <param name="capability">能力</param>
    /// <param name="cell">組</param>
    /// <returns>形</returns>
    public static Form? FormAt(Capability capability, Cell cell) =>
        ProvisionAt(capability, cell) is { } provision ? Forms.FormOf(provision) : null;

    private static IEnumerable<Cell> Next(Cell cell)
    {
        var version = IndexOf(SupportRange.LanguageVersions, cell.Version);
        if (version + 1 < SupportRange.LanguageVersions.Count)
        {
            yield return cell with
            {
                Version = SupportRange.LanguageVersions[version + 1],
            };
        }

        var runtime = IndexOf(SupportRange.Runtimes, cell.Runtime);
        if (runtime + 1 < SupportRange.Runtimes.Count)
        {
            yield return cell with
            {
                Runtime = SupportRange.Runtimes[runtime + 1],
            };
        }
    }

    private static int IndexOf<T>(IReadOnlyList<T> list, T item)
    {
        for (var index = 0; index < list.Count; index++)
        {
            if (EqualityComparer<T>.Default.Equals(list[index], item))
            {
                return index;
            }
        }

        return -1;
    }
}
