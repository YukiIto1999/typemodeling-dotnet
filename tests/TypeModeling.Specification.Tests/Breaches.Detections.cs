using TypeModeling.Specification;
using static TypeModeling.Specification.Tests.Sample;

namespace TypeModeling.Specification.Tests;

/// <summary>提供できない帯の検出の破り方</summary>
internal static partial class Breaches
{
    private static IEnumerable<Breach> Detections() =>
        UnwritableDetections().Concat(CompilerDetections()).Concat(AttemptedDetections());

    /// <summary>書く形が無いことの説明の破り方</summary>
    /// <returns>破り方</returns>
    private static IEnumerable<Breach> UnwritableDetections()
    {
        yield return new(
            "書く形が無いことの説明が無い",
            WithoutMigration(capability =>
                capability with
                {
                    Bands = [Whole(new Provision.Impossible("理由", new Detection.Unwritable("")))],
                }
            ) with
            {
                Diagnostics = [],
            },
            [
                nameof(CompletenessRules.DeviationsExplainThemselves),
                nameof(CompletenessRules.CatalogIsPopulated),
            ]
        );
    }

    /// <summary>コンパイラの診断の ID の破り方</summary>
    /// <returns>破り方</returns>
    private static IEnumerable<Breach> CompilerDetections()
    {
        yield return new(
            "コンパイラの診断の ID が CS と 4 桁の数字でない",
            WithoutMigration(capability =>
                capability with
                {
                    Bands =
                    [
                        Whole(
                            new Provision.Impossible(
                                "理由",
                                new Detection.RejectedByCompiler(LibraryForm, ["CS8701", "9382"])
                            )
                        ),
                    ],
                }
            ) with
            {
                Diagnostics = [],
            },
            [
                nameof(CompletenessRules.DeviationsExplainThemselves),
                nameof(CompletenessRules.CatalogIsPopulated),
            ]
        );
        yield return new(
            "コンパイラの診断の ID が無い",
            WithoutMigration(capability =>
                capability with
                {
                    Bands =
                    [
                        Whole(
                            new Provision.Impossible(
                                "理由",
                                new Detection.RejectedByCompiler(LibraryForm, [])
                            )
                        ),
                    ],
                }
            ) with
            {
                Diagnostics = [],
            },
            [
                nameof(CompletenessRules.DeviationsExplainThemselves),
                nameof(CompletenessRules.CatalogIsPopulated),
            ]
        );
    }

    /// <summary>書こうとした形と同じ名前の別の形の破り方</summary>
    /// <returns>破り方</returns>
    private static IEnumerable<Breach> AttemptedDetections()
    {
        yield return new(
            "書こうとした形が同じ名前の別の形と違う",
            WithCapability(capability =>
                capability with
                {
                    Bands =
                    [
                        capability.Bands[0] with
                        {
                            Runtimes = [Runtime.Net10, Runtime.Net11],
                        },
                        capability.Bands[0] with
                        {
                            Provision = new Provision.Impossible(
                                "理由",
                                new Detection.RejectedByCompiler(
                                    LibraryForm with
                                    {
                                        Example = "別の書き方",
                                    },
                                    ["CS8701"]
                                )
                            ),
                            Runtimes = [Runtime.NetStandard20],
                        },
                        capability.Bands[1],
                    ],
                }
            ),
            [nameof(CompletenessRules.IdentifiersAreUnique)]
        );
    }
}
