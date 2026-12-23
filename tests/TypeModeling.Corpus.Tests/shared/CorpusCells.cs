using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>仕様のモデルからのセルの作り方</summary>
/// <remarks>
/// 前方互換: 形 F の各節を、節の版と F を提供する帯の最初の版の遅い方から C# 15 までの全ての版と、その帯の最も古い実行時以上の全ての実行時で、
/// case の期待と比べる。同じ形の新しい節が書けるようになった版でも、古い節を据え置いて確かめる。廃止を予告中の形の節は、形が書ける版から全ての版と実行時で確かめる。
/// 検出: F を試行の形に名指す提供できない帯の版と実行時で、その版以下で最も新しい節の検出を確かめる。
/// 差分の oracle: C# 15 と net11.0 で言語が F を提供するなら、F の最も新しい節を言語だけで compile して確かめる。TypeModeling を名指す節はライブラリとの結合の試験なので除く。
/// 移行の連鎖は <see cref="CorpusChains"/> が作る。版はコンパイラが受け付けるものに限る
/// </remarks>
internal static class CorpusCells
{
    /// <summary>差分の oracle の実行時。言語の union の型を framework が持つ</summary>
    private const Runtime OracleRuntime = Runtime.Net11;

    /// <summary>言語の版と実行時ごとの、版を上げた古い形のコードに出てよい診断の ID</summary>
    /// <remarks>その組で後の形を提供する移行の code fix が直す診断と、その組を覆う提供できない帯がライブラリの診断で検出する試行の形の診断</remarks>
    private static readonly Dictionary<Specification.Cell, HashSet<string>> UpgradeDiagnostics = Specification.Cells.All.ToDictionary(
        place => place,
        place =>
        {
            var capabilities = Catalog.Current.Capabilities.Select(entry => entry.Value).ToArray();
            var fixes = capabilities
                .SelectMany(capability => Migrations(capability).Where(migration => Specification.Cells.FormAt(capability, place)?.Id == migration.To.Id))
                .SelectMany(migration => migration.Fix.Fixes.Select(diagnostic => diagnostic.Id));
            var detections = capabilities
                .SelectMany(capability => capability.Bands.Where(band => band.Covers(place.Version, place.Runtime)))
                .Select(band => band.Provision is Provision.Impossible { Detection: Detection.ReportedBy reported } ? reported.Diagnostic.Id : null)
                .OfType<string>();
            return fixes.Concat(detections).ToHashSet(StringComparer.Ordinal);
        }
    );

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

            errors.AddRange(
                @case
                    .Sections.GroupBy(section => (section.FormId, section.From))
                    .Where(group => group.Count() > 1)
                    .Select(group => $"{capability.Id}/{@case.Name}/{group.Key.FormId}: 同じ形の節が同じ版 {group.Key.From} から二つある")
            );
            foreach (var formId in @case.Sections.Select(section => section.FormId).Distinct(StringComparer.Ordinal))
            {
                Detect(compiler, capability, @case, formId, cells, errors);
                if (Oracle(compiler, capability, @case, formId) is { } oracle)
                {
                    cells.Add(oracle.Key, oracle);
                }
            }

            foreach (var section in @case.Sections)
            {
                Place(compiler, capability, @case, section, cells, errors);
            }

            foreach (var chain in CorpusChains.Plan(compiler, capability, @case, errors))
            {
                cells.Add(chain.Key, chain);
            }
        }

        return new([.. cells.Values], errors);
    }

    /// <summary>能力の帯の境界の移行と、廃止を予告中の形の移行</summary>
    /// <param name="capability">能力</param>
    /// <returns>移行</returns>
    public static IEnumerable<Migration> Migrations(Capability capability) =>
        capability.Migrations.Concat(capability.RetiredForms.Select(retired => retired.Migration));

    /// <summary>能力が書ける形と試行の形の ID</summary>
    /// <param name="capability">能力</param>
    /// <returns>帯が提供する形と、提供できない帯がコンパイラの拒否かライブラリの報告を確かめる試行の形</returns>
    public static IEnumerable<string> FormIds(Capability capability) =>
        capability.Bands.Select(band => Provided(band) ?? Attempted(band).Form?.Id).OfType<string>().Distinct(StringComparer.Ordinal);

    /// <summary>形を使う実行時</summary>
    /// <param name="capability">能力</param>
    /// <param name="formId">形</param>
    /// <returns>形を提供する帯の最も古い実行時以上の実行時。廃止を予告中の形は全ての実行時</returns>
    public static IEnumerable<Runtime> RuntimesOf(Capability capability, string formId) =>
        IsRetired(capability, formId)
            ? SupportRange.Runtimes
            : SupportRange.Runtimes.Where(runtime => capability.Bands.Any(band => Provided(band) == formId && band.Runtimes.Min() <= runtime));

    private static void Place(Compiler compiler, Capability capability, CorpusCase @case, FormSection section, Dictionary<string, Cell> cells, List<string> errors)
    {
        var where = $"{capability.Id}/{@case.Name}/{@case.Label(section)}";
        var providing = capability.Bands.Where(band => Provided(band) == section.FormId).ToArray();
        if (section.Overrides && !providing.All(band => band.Provision is Provision.ByAlternative))
        {
            errors.Add($"{where}: 節だけの期待は、全ての帯で参照と違う意味(ByAlternative)の形にだけ書ける");
        }

        var nullable = Written(capability, @case, section) >= LanguageVersion.CSharp8;
        foreach (var (version, runtime) in ForwardPlaces(capability, @case, section).Where(place => place.Version <= SupportRange.MaximumLanguageVersion(compiler)))
        {
            var cell = new Cell($"corpus:{compiler}:{where}@{version}/{runtime}", @case, section, version, runtime, Semantics(capability, @case, section, section.FormId, version, runtime, nullable))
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
    /// <returns>節の版と形を提供する帯の最初の版の遅い方から C# 15 までの版と、帯の最も古い実行時以上の実行時の組</returns>
    public static IEnumerable<(LanguageVersion Version, Runtime Runtime)> ForwardPlaces(Capability capability, CorpusCase @case, FormSection section)
    {
        var earliest = Later(section.From, @case.Requires);
        if (capability.RetiredForms.FirstOrDefault(retired => retired.Migration.From.Id == section.FormId) is { } retired)
        {
            return Places(Later(earliest, retired.Migration.From.Requires), SupportRange.LanguageVersions[^1], SupportRange.Runtimes);
        }

        return capability
            .Bands.Where(band => Provided(band) == section.FormId)
            .SelectMany(band => Places(Later(earliest, band.From), SupportRange.LanguageVersions[^1], [.. SupportRange.Runtimes.Where(runtime => runtime >= band.Runtimes.Min())]))
            .Distinct();
    }

    /// <summary>節を書いた版。前方互換で確かめる最も古い版</summary>
    /// <param name="capability">能力</param>
    /// <param name="case">case</param>
    /// <param name="section">節</param>
    /// <returns>前方互換の版の最小。無ければ節の版</returns>
    public static LanguageVersion Written(Capability capability, CorpusCase @case, FormSection section) =>
        ForwardPlaces(capability, @case, section).Select(place => (LanguageVersion?)place.Version).Min() ?? section.From;

    /// <summary>版と実行時で形の節に期待する意味</summary>
    /// <param name="capability">能力</param>
    /// <param name="case">case</param>
    /// <param name="section">形の節。null なら case の共通の期待</param>
    /// <param name="formId">形</param>
    /// <param name="version">言語の版</param>
    /// <param name="runtime">実行時</param>
    /// <param name="nullable">セルが nullable の文脈を有効にするか</param>
    /// <returns>case の期待と、仕様のモデルから導いた出てよい診断</returns>
    public static CellExpectation.Semantics Semantics(Capability capability, CorpusCase @case, FormSection? section, string formId, LanguageVersion version, Runtime runtime, bool nullable)
    {
        var allowed = new HashSet<string>(UpgradeDiagnostics[new(version, runtime)], StringComparer.Ordinal);
        if (capability.RetiredForms.FirstOrDefault(retired => retired.Migration.From.Id == formId) is { } retired)
        {
            allowed.Add(retired.Notice.Id);
        }

        return new(@case.ExpectationsFor(section, nullable), @case.PrintsFor(section), allowed);
    }

    private static void Detect(Compiler compiler, Capability capability, CorpusCase @case, string formId, Dictionary<string, Cell> cells, List<string> errors)
    {
        var where = $"{capability.Id}/{@case.Name}";
        var providing = capability.Bands.Where(band => Provided(band) == formId).ToArray();
        var attempting = capability.Bands.Where(band => Attempted(band).Form?.Id == formId).ToArray();
        if (providing.Length + attempting.Length == 0 && !IsRetired(capability, formId))
        {
            errors.Add($"{where}/{formId}: 能力の帯が提供も試行もしない形");
            return;
        }

        errors.AddRange(
            providing
                .SelectMany(band => SupportRange.LanguageVersions.Where(version => band.From <= version && version >= @case.Requires))
                .Distinct()
                .Where(version => @case.SectionFor(formId, version) is null)
                .Select(version => $"{where}/{formId}@{version}: この版で使う節が無い。from を下げるか requires を上げる")
        );

        var attempts = attempting.SelectMany(band => Places(band.From, band.To, band.Runtimes).Select(place => (place.Version, place.Runtime, Expected: Attempted(band).Expected!)));
        foreach (var (version, runtime, expected) in attempts.Where(place => place.Version <= SupportRange.MaximumLanguageVersion(compiler) && place.Version >= @case.Requires))
        {
            if (@case.SectionFor(formId, version) is not { } section)
            {
                errors.Add($"{where}/{formId}@{version}: この版で使う節が無い。from を下げるか requires を上げる");
                continue;
            }

            var cell = new Cell($"corpus:{compiler}:{where}/{@case.Label(section)}@{version}/{runtime}", @case, section, version, runtime, expected);
            if (!cells.TryAdd(cell.Key, cell))
            {
                errors.Add($"{cell.Key}: 形を提供する帯と、形を試行に名指す帯が重なる");
            }
        }
    }

    private static Cell? Oracle(Compiler compiler, Capability capability, CorpusCase @case, string formId)
    {
        var version = SupportRange.LanguageVersions[^1];
        if (
            !ProvidedByLanguage(capability, formId)
            || SupportRange.MaximumLanguageVersion(compiler) < version
            || version < @case.Requires
            || @case.SectionFor(formId, version) is not { } section
            || NamesLibrary(@case, section)
        )
        {
            return null;
        }

        var nullable = Written(capability, @case, section) >= LanguageVersion.CSharp8;
        var semantics = new CellExpectation.Semantics(
            [.. @case.ExpectationsFor(section, nullable).Where(expectation => CorpusHost.IsLanguageDiagnostic(expectation.Id))],
            @case.PrintsFor(section),
            new HashSet<string>()
        );
        var key = $"corpus:{compiler}:{capability.Id}/{@case.Name}/{@case.Label(section)}@{version}/{OracleRuntime}/oracle";
        return new Cell(key, @case, section, version, OracleRuntime, new CellExpectation.Reference(semantics)) { Nullable = nullable };
    }

    /// <summary>言語が C# 15 と net11.0 で形を提供するか</summary>
    /// <param name="capability">能力</param>
    /// <param name="formId">形</param>
    /// <returns>その組を覆う帯が形を ByLanguage で提供するなら true</returns>
    public static bool ProvidedByLanguage(Capability capability, string formId) =>
        capability.Bands.Any(band => band.Provision is Provision.ByLanguage language && language.Form.Id == formId && band.Covers(SupportRange.LanguageVersions[^1], OracleRuntime));

    /// <summary>oracle に置く source が TypeModeling の名前空間を名指すか、generator の case の宣言を書くか</summary>
    /// <remarks>
    /// それらの節はライブラリの型か generator と結んで意味を持つので、言語だけの oracle を作らず、ライブラリを参照する前方互換のセルが確かめる。
    /// generator の case の宣言は、本体の無い partial void Case(T value) の method である
    /// </remarks>
    /// <param name="case">case</param>
    /// <param name="section">言語の形の節</param>
    /// <returns>shared(言語の shared があればそれ)、節、別の assembly のどれかが名指すか宣言を書けば true</returns>
    private static bool NamesLibrary(CorpusCase @case, FormSection section) =>
        new[] { @case.LanguageShared ?? @case.Shared, section.Text, section.Library ?? "" }.Any(source =>
            Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes().Any(node => node switch
            {
                IdentifierNameSyntax name => name.Identifier.ValueText == "TypeModeling",
                MethodDeclarationSyntax { Identifier.ValueText: "Case", Body: null, ExpressionBody: null } method =>
                    method.Modifiers.Any(modifier => modifier.ValueText == "partial"),
                _ => false,
            })
        );

    private static bool IsRetired(Capability capability, string formId) => capability.RetiredForms.Any(retired => retired.Migration.From.Id == formId);

    private static LanguageVersion Later(LanguageVersion first, LanguageVersion second) => first > second ? first : second;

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
