using Microsoft.CodeAnalysis;
using TypeModeling.Specification;

namespace TypeModeling.Analyzers.Tests;

/// <summary>仕様の catalog の一つの診断と実装と AnalyzerReleases の表の食い違い</summary>
internal static partial class CatalogAgreement
{
    private const string Category = "TypeModeling";

    /// <summary>一つの ID の食い違い</summary>
    /// <param name="id">診断の ID</param>
    /// <param name="spec">catalog の診断
    /// catalog に無いときの null</param>
    /// <param name="implemented">実装の診断</param>
    /// <returns>食い違いの説明
    /// 一致するときの空</returns>
    public static IReadOnlyList<string> Problems(
        string id,
        DiagnosticSpec? spec,
        ImplementedRules implemented
    )
    {
        var history = ReleaseFiles.Histories.GetValueOrDefault(id);
        return spec switch
        {
            null => ["catalog に無い。仕様に足すか、実装と AnalyzerReleases から消す"],
            { Mechanism: DiagnosticMechanism.Analyzer } =>
            [
                .. AnalyzerProblems(
                    spec,
                    implemented.Descriptors.GetValueOrDefault(id) ?? [],
                    history
                ),
            ],
            { Mechanism: DiagnosticMechanism.Suppressor } =>
            [
                .. SuppressorProblems(spec, implemented, history),
            ],
            { Mechanism: DiagnosticMechanism.Build } =>
            [
                .. BuildProblems(spec, implemented, history),
            ],
        };
    }

    private static IEnumerable<string> AnalyzerProblems(
        DiagnosticSpec spec,
        IReadOnlyList<DiagnosticDescriptor> descriptors,
        RuleHistory? history
    )
    {
        if (spec.Lifecycle is Lifecycle.Removed removed)
        {
            return descriptors.Count > 0
                ? ["廃止した診断の記述子が実装に残る"]
                : RemovedProblems(removed, history);
        }

        var added = spec.Lifecycle is Lifecycle.Shipped shipped
            ? shipped.Release
            : ReleaseFiles.Unshipped;
        return DescriptorProblems(spec, descriptors).Concat(ReleaseProblems(spec, added, history));
    }

    private static IEnumerable<string> DescriptorProblems(
        DiagnosticSpec spec,
        IReadOnlyList<DiagnosticDescriptor> descriptors
    )
    {
        if (descriptors.Count != 1)
        {
            yield return descriptors.Count == 0
                ? "記述子が実装に無い(未実装か、generator の記述子が public static field でない)"
                : "同じ ID の異なる記述子が実装に複数ある";
            yield break;
        }

        var descriptor = descriptors[0];
        var actual = descriptor.IsEnabledByDefault
            ? descriptor.DefaultSeverity.ToString()
            : nameof(DiagnosticLevel.Disabled);
        if (actual != Severity(spec))
        {
            yield return $"記述子の既定の重大度が {actual} で、catalog は {Severity(spec)}";
        }

        if (
            spec.DefaultLevel == DiagnosticLevel.Disabled
            && descriptor.DefaultSeverity == DiagnosticSeverity.Hidden
        )
        {
            yield return "既定で無効な診断の記述子の重大度が Hidden で、有効にしても build を止めない";
        }

        if (descriptor.Category != Category)
        {
            yield return $"記述子の分類が {descriptor.Category}";
        }

        if (
            descriptor.CustomTags.Contains(WellKnownDiagnosticTags.NotConfigurable)
            == spec.Configurable
        )
        {
            yield return spec.Configurable
                ? "記述子が NotConfigurable で、catalog は設定で変えられる"
                : "記述子が NotConfigurable でない";
        }
    }

    private static IEnumerable<string> ReleaseProblems(
        DiagnosticSpec spec,
        string added,
        RuleHistory? history
    )
    {
        if (history is null)
        {
            yield return added == ReleaseFiles.Unshipped
                ? "AnalyzerReleases.Unshipped.md の New に無い"
                : $"AnalyzerReleases.Shipped.md の {added} の節の New に無い";
            yield break;
        }

        if (history.Added != added)
        {
            yield return $"AnalyzerReleases の New が {history.Added} の節にあり、catalog の出荷は {added}";
        }

        if (history.Removed is not null)
        {
            yield return $"AnalyzerReleases の {history.Removed} の節で Removed になっている";
        }

        if (history.Current.Severity != Severity(spec) || history.Current.Category != Category)
        {
            yield return $"AnalyzerReleases の行が {history.Current.Category} | {history.Current.Severity} で、catalog は {Category} | {Severity(spec)}";
        }
    }

    private static IEnumerable<string> RemovedProblems(
        Lifecycle.Removed removed,
        RuleHistory? history
    )
    {
        var expected = ReleaseFiles.ShippedSections.Any(section =>
            section.Version == removed.Release
        )
            ? removed.Release
            : ReleaseFiles.Unshipped;
        return history?.Removed == expected
            ? []
            :
            [
                $"AnalyzerReleases の Removed が {history?.Removed ?? "無く"}、catalog の廃止は {removed.Release}",
            ];
    }

    private static string Severity(DiagnosticSpec spec) => spec.DefaultLevel.ToString();
}
