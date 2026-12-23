using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>仕様のモデルからのセルの作り方</summary>
/// <remarks>
/// 前方互換: 形 F の各節の節の版と F を提供する帯の最初の版の遅い方から C# 15 までの全ての版とその帯の最も古い実行時以上の全ての実行時での case の期待との比較
/// 同じ形の新しい節が書けるようになった版でも据え置いた古い節の確認
/// 撤去した形の節の前方互換のセルを作らず移行の連鎖の出発点にだけ使う扱い
/// 検出: F を試行の形に名指す提供できない帯の版と実行時でのその版以下で最も新しい節の検出の確認
/// 差分の oracle: C# 15 と net11.0 で言語が F を提供するときの F の最も新しい節の言語だけでの compile の確認
/// TypeModeling を名指す節の除外(ライブラリとの結合の試験)
/// 移行の連鎖の作成の <see cref="CorpusChains"/>
/// コンパイラが受け付けるものに限る版
/// </remarks>
internal static partial class CorpusCells
{
    /// <summary>
    /// 差分の oracle の実行時
    /// 言語の union の型を持つ framework
    /// </summary>
    private const Runtime OracleRuntime = Runtime.Net11;

    /// <summary>言語の版と実行時ごとの版を上げた古い形のコードに出てよい診断の ID</summary>
    /// <remarks>その組で後の形を提供する移行の code fix が直す診断とその組を覆う提供できない帯がライブラリの診断で検出する試行の形の診断</remarks>
    private static readonly Dictionary<Specification.Cell, HashSet<string>> UpgradeDiagnostics =
        Specification.Cells.All.ToDictionary(
            place => place,
            place =>
            {
                var capabilities = Catalog
                    .Current.Capabilities.Select(entry => entry.Value)
                    .ToArray();
                var fixes = capabilities
                    .SelectMany(capability =>
                        Migrations(capability)
                            .Where(migration =>
                                Specification.Cells.FormAt(capability, place)?.Id == migration.To.Id
                            )
                    )
                    .SelectMany(migration =>
                        migration.Fix.Fixes.Select(diagnostic => diagnostic.Id)
                    );
                var detections = capabilities
                    .SelectMany(capability =>
                        capability.Bands.Where(band => band.Covers(place.Version, place.Runtime))
                    )
                    .Select(band =>
                        band.Provision
                            is Provision.Impossible { Detection: Detection.ReportedBy reported }
                            ? reported.Diagnostic.Id
                            : null
                    )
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
        var capabilities = Catalog.Current.Capabilities.ToDictionary(
            entry => entry.Value.Id,
            entry => entry.Value,
            StringComparer.Ordinal
        );
        var cells = new Dictionary<string, Cell>(StringComparer.Ordinal);
        var errors = new List<string>();
        foreach (var @case in cases)
        {
            if (
                capabilities.GetValueOrDefault(@case.CapabilityId) is not { } capability
                || !capability.Verifications.Contains(Verification.Corpus)
            )
            {
                errors.Add(
                    $"{@case.CapabilityId}/{@case.Name}: corpus の検査を持つ仕様の能力でない"
                );
                continue;
            }

            errors.AddRange(
                @case
                    .Sections.GroupBy(section => (section.FormId, section.From))
                    .Where(group => group.Count() > 1)
                    .Select(group =>
                        $"{capability.Id}/{@case.Name}/{group.Key.FormId}: 同じ形の節が同じ版 {group.Key.From} から二つある"
                    )
            );
            foreach (
                var formId in @case
                    .Sections.Select(section => section.FormId)
                    .Distinct(StringComparer.Ordinal)
            )
            {
                Detect(compiler, capability, @case, formId, cells, errors);
                if (Oracle(compiler, capability, @case, formId) is { } oracle)
                {
                    cells.Add(oracle.Key, oracle);
                }
            }

            foreach (
                var section in @case.Sections.Where(section =>
                    !IsRetired(capability, section.FormId)
                )
            )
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

    /// <summary>能力の帯の境界の移行と撤去した形の移行</summary>
    /// <param name="capability">能力</param>
    /// <returns>移行</returns>
    public static IEnumerable<Migration> Migrations(Capability capability) =>
        capability.Migrations.Concat(capability.RetiredForms.Select(retired => retired.Migration));

    /// <summary>能力が書ける形と試行の形の ID</summary>
    /// <param name="capability">能力</param>
    /// <returns>帯が提供する形と提供できない帯がコンパイラの拒否かライブラリの報告を確かめる試行の形</returns>
    public static IEnumerable<string> FormIds(Capability capability) =>
        capability
            .Bands.Select(band => Provided(band) ?? Attempted(band).Form?.Id)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal);

    /// <summary>形を使う実行時</summary>
    /// <param name="capability">能力</param>
    /// <param name="formId">形</param>
    /// <returns>
    /// 形を提供する帯の最も古い実行時以上の実行時
    /// 撤去した形での全ての実行時
    /// </returns>
    public static IEnumerable<Runtime> RuntimesOf(Capability capability, string formId) =>
        IsRetired(capability, formId)
            ? SupportRange.Runtimes
            : SupportRange.Runtimes.Where(runtime =>
                capability.Bands.Any(band =>
                    Provided(band) == formId && band.Runtimes.Min() <= runtime
                )
            );

    private static bool IsRetired(Capability capability, string formId) =>
        capability.RetiredForms.Any(retired => retired.Migration.From.Id == formId);

    private static LanguageVersion Later(LanguageVersion first, LanguageVersion second) =>
        first > second ? first : second;

    private static IEnumerable<(LanguageVersion Version, Runtime Runtime)> Places(
        LanguageVersion from,
        LanguageVersion to,
        IReadOnlyList<Runtime> runtimes
    ) =>
        SupportRange
            .LanguageVersions.Where(version => from <= version && version <= to)
            .SelectMany(version => runtimes.Select(runtime => (version, runtime)));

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
            Provision.Impossible { Detection: Detection.RejectedByCompiler rejected } => (
                rejected.Attempted,
                new CellExpectation.Rejected(rejected.DiagnosticIds)
            ),
            Provision.Impossible { Detection: Detection.ReportedBy reported } => (
                reported.Attempted,
                new CellExpectation.Reported(reported.Diagnostic.Id)
            ),
            Provision.ByLanguage
            or Provision.ByLibrary
            or Provision.ByAlternative
            or Provision.Impossible { Detection: Detection.Unwritable } => (null, null),
        };
}
