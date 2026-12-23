using TypeModeling.Specification;

namespace TypeModeling.Analyzers.Tests;

/// <summary>analyzer 以外の仕組みの診断と実装と AnalyzerReleases の表の食い違い</summary>
internal static partial class CatalogAgreement
{
    private static IEnumerable<string> SuppressorProblems(
        DiagnosticSpec spec,
        ImplementedRules implemented,
        RuleHistory? history
    )
    {
        var suppression = implemented.Suppressions.GetValueOrDefault(spec.Id);
        var problems = new List<string>();
        if (spec.Lifecycle is Lifecycle.Removed)
        {
            problems.AddRange(suppression is null ? [] : ["廃止した抑止が実装に残る"]);
        }
        else if (suppression is null)
        {
            problems.Add("抑止の記述子が実装に無い(未実装)");
        }
        else if (suppression.SuppressedDiagnosticId != spec.LanguageCounterpart)
        {
            problems.Add(
                $"抑止の対象が {suppression.SuppressedDiagnosticId} で、catalog は {spec.LanguageCounterpart}"
            );
        }

        return problems.Concat(ForeignProblems(spec, implemented, history));
    }

    private static IEnumerable<string> BuildProblems(
        DiagnosticSpec spec,
        ImplementedRules implemented,
        RuleHistory? history
    )
    {
        var tasks = implemented.BuildCodes.GetValueOrDefault(spec.Id);
        var expected = spec.DefaultLevel == DiagnosticLevel.Error ? "Error" : "Warning";
        var problems = (spec.Lifecycle, tasks) switch
        {
            (Lifecycle.Removed, null) => [],
            (Lifecycle.Removed, _) => ["廃止した build の診断が MSBuild のファイルに残る"],
            (Lifecycle.Shipped or Lifecycle.Unshipped, null) =>
            [
                "build の診断が MSBuild のファイルに無い(未実装)",
            ],
            (Lifecycle.Shipped or Lifecycle.Unshipped, _)
                when tasks.All(task => task == expected) => [],
            (Lifecycle.Shipped or Lifecycle.Unshipped, _) => new[]
            {
                $"build の診断を {string.Join(" と ", tasks.Order(StringComparer.Ordinal))} の task で出し、catalog は {expected}",
            },
        };
        return problems.Concat(ForeignProblems(spec, implemented, history));
    }

    private static IEnumerable<string> ForeignProblems(
        DiagnosticSpec spec,
        ImplementedRules implemented,
        RuleHistory? history
    )
    {
        if (history is not null)
        {
            yield return $"{spec.Mechanism} の診断が AnalyzerReleases に載る";
        }

        if (implemented.Descriptors.ContainsKey(spec.Id))
        {
            yield return $"{spec.Mechanism} の診断と同じ ID の記述子が analyzer にある";
        }
    }
}
