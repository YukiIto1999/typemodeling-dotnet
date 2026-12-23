using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>仕様の形と移行の連鎖と差分の oracle を corpus が覆うことの照合</summary>
/// <remarks>
/// key の次の三つ
/// 形「corpus-coverage:{能力}/{形}」: corpus の検査を持つ能力の帯が提供する形と提供できない帯が検出を確かめる試行の形でのどれかの case にその節があるときの覆い
/// 移行の連鎖「corpus-coverage:{能力}/{出発点の形}&gt;{段の後の形}&gt;…」: 帯が提供する形と撤去した形を出発点にした実行時ごとの C# 15 の形までの移行の道での出発点の形の節を持ち道のどの移行の除外も名指さない case があるときの覆い
/// 差分の oracle「corpus-coverage:{能力}/{case}/oracle」: C# 15 と net11.0 で言語が形を提供する能力でのライブラリが参照の意味と同じ意味で提供する形(ByLibrary)の節を持つ case ごとの言語の形の節を同じ case か同じ能力の「{case}-on-language-{何か}」の case に持つときの覆い
/// 後者: shared の宣言を言語の形(union 宣言など)で書き直した対の case でライブラリの形にだけ出る診断を共通の期待に持つ case が使う case
/// 参照と違う意味の代わりの形(ByAlternative)の差への対応を求めない扱い
/// 理由: 帯の差と理由による説明
/// </remarks>
internal static class CorpusCoverage
{
    /// <summary>この照合の key の先頭</summary>
    public const string Scope = "corpus-coverage:";

    /// <summary>case が仕様の形と移行の連鎖と差分の oracle を覆うかの結果</summary>
    /// <param name="cases">case</param>
    /// <returns>評価した key と覆わない key</returns>
    public static CheckOutcome Outcome(IReadOnlyList<CorpusCase> cases)
    {
        var written = cases
            .SelectMany(@case => @case.Sections.Select(section => $"{Scope}{@case.CapabilityId}/{section.FormId}"))
            .ToHashSet(StringComparer.Ordinal);
        var capabilities = Catalog.Current.Capabilities.Select(entry => entry.Value).ToArray();
        var forms = capabilities
            .Where(capability => capability.Verifications.Contains(Verification.Corpus))
            .SelectMany(capability => CorpusCells.FormIds(capability).Select(form => $"{Scope}{capability.Id}/{form}"))
            .ToArray();
        var chains = capabilities.SelectMany(capability => Chains(capability, cases)).DistinctBy(chain => chain.Key, StringComparer.Ordinal).ToArray();
        var oracles = capabilities.SelectMany(capability => Oracles(capability, cases)).ToArray();
        var failures = forms
            .Where(key => !written.Contains(key))
            .Select(key => (Key: key, Reason: "どの case にもこの形の節が無い"))
            .Concat(chains.Where(chain => !chain.Covered).Select(chain => (chain.Key, Reason: "出発点の形の節を持ち、道の移行の除外を名指さない case が無い")))
            .Concat(oracles.Where(oracle => !oracle.Covered).Select(oracle => (oracle.Key, oracle.Reason)))
            .ToDictionary(failure => failure.Key, failure => failure.Reason, StringComparer.Ordinal);
        return new CheckOutcome([.. forms, .. chains.Select(chain => chain.Key), .. oracles.Select(oracle => oracle.Key)], failures);
    }

    private static IEnumerable<(string Key, bool Covered)> Chains(Capability capability, IReadOnlyList<CorpusCase> cases)
    {
        var starts = CorpusCells.FormIds(capability).Concat(capability.RetiredForms.Select(retired => retired.Migration.From.Id)).Distinct(StringComparer.Ordinal);
        foreach (var start in starts)
        {
            foreach (var path in SupportRange.Runtimes.Select(runtime => CorpusChains.Path(capability, start, runtime)).OfType<IReadOnlyList<Migration>>().Where(path => path.Count > 0))
            {
                yield return (
                    $"{Scope}{capability.Id}/{start}>{string.Join(">", path.Select(migration => migration.To.Id))}",
                    cases.Any(@case =>
                        @case.CapabilityId == capability.Id
                        && @case.Sections.Any(section => section.FormId == start)
                        && (CorpusChains.ExcludedMigration(capability, @case) is not { } excluded || !path.Contains(excluded))
                    )
                );
            }
        }
    }

    private static IEnumerable<(string Key, bool Covered, string Reason)> Oracles(Capability capability, IReadOnlyList<CorpusCase> cases)
    {
        var language = CorpusCells.FormIds(capability).FirstOrDefault(form => CorpusCells.ProvidedByLanguage(capability, form));
        if (language is null || !capability.Verifications.Contains(Verification.Corpus))
        {
            yield break;
        }

        var libraries = capability.Bands.Select(band => band.Provision).OfType<Provision.ByLibrary>().Select(library => library.Form.Id).ToHashSet(StringComparer.Ordinal);
        var own = cases.Where(@case => @case.CapabilityId == capability.Id).ToArray();
        foreach (var @case in own.Where(@case => @case.Sections.Any(section => libraries.Contains(section.FormId))))
        {
            yield return (
                $"{Scope}{capability.Id}/{@case.Name}/oracle",
                own.Any(candidate =>
                    (ReferenceEquals(candidate, @case) || candidate.Name.StartsWith($"{@case.Name}-on-language-", StringComparison.Ordinal))
                    && candidate.SectionFor(language, SupportRange.LanguageVersions[^1]) is not null
                ),
                $"ライブラリの形の節を持つのに、C# 15 で言語が提供する形 {language} の節が同じ case にも「{@case.Name}-on-language-…」の case にも無い。言語の形の節を足し、言語の実コンパイラを期待の出所にする"
            );
        }
    }
}
