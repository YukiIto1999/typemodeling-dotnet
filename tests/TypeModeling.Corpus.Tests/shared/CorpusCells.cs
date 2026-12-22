using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>セルで確かめること</summary>
internal abstract record CellExpectation
{
    private CellExpectation() { }

    /// <summary>参照の意味と同じ結果。診断の (ID, label) の多重集合と、Probe.Run の戻り値</summary>
    /// <param name="Diagnostics">期待の診断</param>
    /// <param name="Prints">Probe.Run の期待の戻り値。null なら実行しない</param>
    public sealed record Semantics(IReadOnlyList<Expectation> Diagnostics, string? Prints) : CellExpectation;

    /// <summary>コンパイラが試行の形を拒否する。ID のどれかの error が出れば合格</summary>
    /// <param name="Ids">拒否の error の ID</param>
    public sealed record Rejected(IReadOnlyList<string> Ids) : CellExpectation;

    /// <summary>ライブラリの診断が試行の形を報告する</summary>
    /// <param name="Id">報告する診断の ID</param>
    public sealed record Reported(string Id) : CellExpectation;

    /// <summary>
    /// 差分の oracle。言語が提供する形を TypeModeling の analyzer と suppressor なしで compile し、
    /// 実コンパイラの言語の診断(CS)と Probe.Run の戻り値が case の期待と同じ
    /// </summary>
    /// <param name="Expected">case の期待のうち言語の診断だけのもの</param>
    public sealed record Reference(Semantics Expected) : CellExpectation;

    /// <summary>
    /// 移行。前の形の節に移行の code fix を診断が尽きるまで適用した source が、後の形の節の期待と同じ結果になる。
    /// 期待が null なら、前の形の節に code fix が直す診断が出ない
    /// </summary>
    /// <param name="Migration">移行</param>
    /// <param name="Expected">後の形の節の期待。case が移行しないなら null</param>
    public sealed record Migrated(Migration Migration, Semantics? Expected) : CellExpectation;
}

/// <summary>corpus の一つのセル。case の形の節を一つの言語の版と実行時で compile する</summary>
/// <param name="Key">
/// 台帳と照らす名前「corpus:{コンパイラ}:{能力}/{case}/{形}@{版}/{実行時}」。差分の oracle は末尾に「/oracle」、移行は形が「{前の形}&gt;{後の形}」
/// </param>
/// <param name="Case">case</param>
/// <param name="Section">使う形の節。移行は前の形の節</param>
/// <param name="Version">言語の版</param>
/// <param name="Runtime">実行時</param>
/// <param name="Expected">確かめること</param>
internal sealed record Cell(string Key, CorpusCase Case, FormSection Section, LanguageVersion Version, Runtime Runtime, CellExpectation Expected);

/// <summary>仕様のモデルと case から作ったセルと、case の書き誤り</summary>
/// <param name="Cells">セル</param>
/// <param name="Errors">case の書き誤り。台帳に載せられない</param>
internal sealed record CellPlan(IReadOnlyList<Cell> Cells, IReadOnlyList<string> Errors);

/// <summary>仕様のモデルからのセルの作り方</summary>
/// <remarks>
/// 形 F の節について、F を提供する帯の最初の版以上の全ての版と、その帯の最も古い実行時以上の全ての実行時(現役と前方互換)で
/// case の期待を確かめ、F を試行の形に名指す提供できない帯の版と実行時で検出を確かめる。版はコンパイラが受け付けるものに限る。
/// 参照の版(C# 15)を受け付けるコンパイラは、その版と host の実行時で言語が F を提供するなら、差分の oracle も確かめる。
/// 移行は前と後の形の節を両方持つ case ごとに、後の形を提供する帯の最初の版(前の形と case が書ける版以上)と、
/// その帯が覆うなら host の実行時、覆わなければ帯の最も古い実行時の一つのセルで確かめる。廃止を予告中の形の節は移行のセルだけを作る
/// </remarks>
internal static class CorpusCells
{
    /// <summary>差分の oracle を compile して実行する、host の実行時</summary>
    private const Runtime OracleRuntime = Runtime.Net10;

    /// <summary>コンパイラの host が走らせるセル</summary>
    /// <param name="compiler">host のコンパイラ</param>
    /// <param name="cases">case</param>
    /// <returns>セルと書き誤り</returns>
    public static CellPlan Plan(Compiler compiler, IReadOnlyList<CorpusCase> cases)
    {
        var capabilities = Catalog.Current.Capabilities.ToDictionary(entry => entry.Value.Id, entry => entry.Value, StringComparer.Ordinal);
        var cells = new Dictionary<string, Cell>(StringComparer.Ordinal);
        var errors = new List<string>();
        foreach (var @case in cases)
        {
            if (capabilities.GetValueOrDefault(@case.CapabilityId) is not { } capability || !capability.Verifications.Contains(Verification.Corpus))
            {
                errors.Add($"{@case.CapabilityId}/{@case.Name}: corpus の検査を持つ仕様の能力でない");
                continue;
            }

            var retired = capability.RetiredForms.Select(form => form.Migration.From.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var formId in @case.Sections.Select(section => section.FormId).Distinct(StringComparer.Ordinal).Where(formId => !retired.Contains(formId)))
            {
                Place(compiler, capability, @case, formId, cells, errors);
            }

            foreach (var migration in Migrations(capability))
            {
                Migrate(compiler, capability, @case, migration, cells, errors);
            }
        }

        return new([.. cells.Values], errors);
    }

    /// <summary>能力の帯の境界の移行と、廃止を予告中の形の移行</summary>
    /// <param name="capability">能力</param>
    /// <returns>移行</returns>
    public static IEnumerable<Migration> Migrations(Capability capability) =>
        capability.Migrations.Concat(capability.RetiredForms.Select(retired => retired.Migration));

    /// <summary>case が移行を確かめるか</summary>
    /// <param name="case">case</param>
    /// <param name="migration">移行</param>
    /// <returns>前と後の形の節を両方持つなら true</returns>
    public static bool Covers(CorpusCase @case, Migration migration) =>
        @case.Sections.Any(section => section.FormId == migration.From.Id) && @case.Sections.Any(section => section.FormId == migration.To.Id);

    private static void Migrate(Compiler compiler, Capability capability, CorpusCase @case, Migration migration, Dictionary<string, Cell> cells, List<string> errors)
    {
        var where = $"{capability.Id}/{@case.Name}/{migration.From.Id}>{migration.To.Id}";
        if (!Covers(@case, migration))
        {
            if (capability.RetiredForms.Any(retired => retired.Migration.From.Id == migration.From.Id) && @case.Sections.Any(section => section.FormId == migration.From.Id))
            {
                errors.Add($"{where}: 廃止を予告中の形の節は、移行の後の形の節と並べる");
            }

            return;
        }

        var earliest = migration.From.Requires > @case.Requires ? migration.From.Requires : @case.Requires;
        var place = capability
            .Bands.Where(band => Provided(band) == migration.To.Id)
            .SelectMany(band =>
                SupportRange.LanguageVersions.Where(version => version >= earliest && band.From <= version && version <= band.To).Select(version => (Version: version, Band: band))
            )
            .OrderBy(candidate => candidate.Version)
            .FirstOrDefault();
        if (place.Band is null)
        {
            errors.Add($"{where}: 後の形を提供する帯が、前の形と case が書ける版を覆わない");
            return;
        }

        if (place.Version > SupportRange.MaximumLanguageVersion(compiler))
        {
            return;
        }

        var runtime = place.Band.Runtimes.Contains(OracleRuntime) ? OracleRuntime : place.Band.Runtimes.Min();
        if (@case.SectionFor(migration.From.Id, place.Version) is not { } from || @case.SectionFor(migration.To.Id, place.Version) is not { } to)
        {
            errors.Add($"{where}@{place.Version}: この版で使う前か後の形の節が無い");
            return;
        }

        var expected = @case.Migrates ? new CellExpectation.Semantics(@case.ExpectationsFor(to, place.Version), @case.PrintsFor(to)) : null;
        var cell = new Cell($"corpus:{compiler}:{where}@{place.Version}/{runtime}", @case, from, place.Version, runtime, new CellExpectation.Migrated(migration, expected));
        cells.Add(cell.Key, cell);
    }

    /// <summary>能力が書ける形と試行の形の ID</summary>
    /// <param name="capability">能力</param>
    /// <returns>帯が提供する形と、提供できない帯がコンパイラの拒否かライブラリの報告を確かめる試行の形</returns>
    public static IEnumerable<string> FormIds(Capability capability) =>
        capability.Bands.Select(band => Provided(band) ?? Attempted(band).Form?.Id).OfType<string>().Distinct(StringComparer.Ordinal);

    private static void Place(Compiler compiler, Capability capability, CorpusCase @case, string formId, Dictionary<string, Cell> cells, List<string> errors)
    {
        var providing = capability.Bands.Where(band => Provided(band) == formId).ToArray();
        var attempting = capability.Bands.Where(band => Attempted(band).Form?.Id == formId).ToArray();
        var where = $"{capability.Id}/{@case.Name}/{formId}";
        if (providing.Length + attempting.Length == 0)
        {
            errors.Add($"{where}: 能力の帯が提供も試行もしない形");
            return;
        }

        if (@case.Sections.Any(section => section.FormId == formId && section.Overrides) && !providing.All(band => band.Provision is Provision.ByAlternative))
        {
            errors.Add($"{where}: 節だけの期待は、全ての帯で参照と違う意味(ByAlternative)の形にだけ書ける");
        }

        var current = providing
            .SelectMany(band => Places(band.From, SupportRange.LanguageVersions[^1], band.Runtimes.Min()))
            .Select(place => (place.Version, place.Runtime, Detection: (CellExpectation?)null));
        var attempts = attempting.SelectMany(band =>
            Places(band.From, band.To, band.Runtimes).Select(place => (place.Version, place.Runtime, Detection: Attempted(band).Expected))
        );
        foreach (var (version, runtime, detection) in current.Distinct().Concat(attempts))
        {
            if (version > SupportRange.MaximumLanguageVersion(compiler) || version < @case.Requires)
            {
                continue;
            }

            if (@case.SectionFor(formId, version) is not { } section)
            {
                errors.Add($"{where}@{version}: この版で使う節が無い。from を下げるか requires を上げる");
                continue;
            }

            var expected = detection ?? new CellExpectation.Semantics(@case.ExpectationsFor(section, version), @case.PrintsFor(section));
            var cell = new Cell($"corpus:{compiler}:{where}@{version}/{runtime}", @case, section, version, runtime, expected);
            if (!cells.TryAdd(cell.Key, cell))
            {
                errors.Add($"{cell.Key}: 形を提供する帯と、形を試行に名指す帯が重なる");
            }
        }

        if (Oracle(compiler, @case, where, formId, providing) is { } oracle)
        {
            cells.Add(oracle.Key, oracle);
        }
    }

    private static Cell? Oracle(Compiler compiler, CorpusCase @case, string where, string formId, Band[] providing)
    {
        var version = SupportRange.LanguageVersions[^1];
        var byLanguage = providing.Any(band => band.Provision is Provision.ByLanguage && band.Covers(version, OracleRuntime));
        if (!byLanguage || SupportRange.MaximumLanguageVersion(compiler) < version || version < @case.Requires || @case.SectionFor(formId, version) is not { } section)
        {
            return null;
        }

        var semantics = new CellExpectation.Semantics(
            [.. @case.ExpectationsFor(section, version).Where(expectation => CorpusHost.IsLanguageDiagnostic(expectation.Id))],
            @case.PrintsFor(section)
        );
        var key = $"corpus:{compiler}:{where}@{version}/{OracleRuntime}/oracle";
        return new Cell(key, @case, section, version, OracleRuntime, new CellExpectation.Reference(semantics));
    }

    private static IEnumerable<(LanguageVersion Version, Runtime Runtime)> Places(LanguageVersion from, LanguageVersion to, Runtime oldest) =>
        Places(from, to, SupportRange.Runtimes.Where(runtime => runtime >= oldest).ToArray());

    private static IEnumerable<(LanguageVersion Version, Runtime Runtime)> Places(LanguageVersion from, LanguageVersion to, IReadOnlyList<Runtime> runtimes) =>
        SupportRange.LanguageVersions.Where(version => from <= version && version <= to).SelectMany(version => runtimes.Select(runtime => (version, runtime)));

    private static string? Provided(Band band) =>
        band.Provision switch
        {
            Provision.ByLanguage language => language.Form.Id,
            Provision.ByLibrary library => library.Form.Id,
            Provision.ByAlternative alternative => alternative.Form.Id,
            Provision.Impossible => null,
        };

    private static (Form? Form, CellExpectation? Expected) Attempted(Band band) =>
        band.Provision switch
        {
            Provision.Impossible { Detection: Detection.RejectedByCompiler rejected } => (rejected.Attempted, new CellExpectation.Rejected(rejected.DiagnosticIds)),
            Provision.Impossible { Detection: Detection.ReportedBy reported } => (reported.Attempted, new CellExpectation.Reported(reported.Diagnostic.Id)),
            _ => (null, null),
        };
}
