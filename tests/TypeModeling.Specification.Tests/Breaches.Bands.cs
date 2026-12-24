using TypeModeling.Specification;
using static TypeModeling.Specification.Tests.Sample;
using Version = TypeModeling.Specification.LanguageVersion;

namespace TypeModeling.Specification.Tests;

/// <summary>帯の規則の破り方</summary>
internal static partial class Breaches
{
    private static IEnumerable<Breach> Bands() =>
        BandExtents().Concat(BandStarts()).Concat(BandRegressions());

    /// <summary>帯の範囲と実行時と重なりの破り方</summary>
    /// <returns>破り方</returns>
    private static IEnumerable<Breach> BandExtents()
    {
        yield return new(
            "帯が対応の範囲の後の版に及ぶ",
            WithCapability(capability =>
                capability with
                {
                    Bands =
                    [
                        capability.Bands[0],
                        new(Version.CSharp15, Version.CSharp16, capability.Bands[1].Provision),
                    ],
                }
            ),
            [nameof(BandRules.BandsLieInsideTheSupportRange)]
        );
        yield return new(
            "帯が実行時を挙げない",
            WithCapability(capability =>
                capability with
                {
                    Bands = [capability.Bands[0], capability.Bands[1] with { Runtimes = [] }],
                }
            ),
            [
                nameof(BandRules.BandsLieInsideTheSupportRange),
                nameof(BandRules.BandsPartitionTheSupportRange),
            ]
        );
        yield return new(
            "帯が重なる",
            WithCapability(capability =>
                capability with
                {
                    Bands =
                    [
                        capability.Bands[0] with
                        {
                            To = Version.CSharp15,
                        },
                        capability.Bands[1],
                    ],
                }
            ),
            [nameof(BandRules.BandsPartitionTheSupportRange)]
        );
    }

    /// <summary>帯の隙間と帯の最初の版の破り方</summary>
    /// <returns>破り方</returns>
    private static IEnumerable<Breach> BandStarts()
    {
        yield return new(
            "帯に隙間がある",
            WithCapability(capability =>
                capability with
                {
                    Bands =
                    [
                        capability.Bands[0] with
                        {
                            To = Version.CSharp13,
                        },
                        capability.Bands[1],
                    ],
                }
            ),
            [nameof(BandRules.BandsPartitionTheSupportRange)]
        );
        yield return new(
            "形が帯の最初の版で書けない",
            WithCapability(capability =>
                capability with
                {
                    Bands =
                    [
                        capability.Bands[0] with
                        {
                            To = Version.CSharp13,
                        },
                        capability.Bands[1] with
                        {
                            From = Version.CSharp14,
                        },
                    ],
                }
            ),
            [nameof(BandRules.FormsAreWritableWhereTheirBandStarts)]
        );
    }

    /// <summary>言語の版と実行時を上げたときの提供の後退の破り方</summary>
    /// <returns>破り方</returns>
    private static IEnumerable<Breach> BandRegressions()
    {
        var impossible = new Provision.Impossible(
            "書けない",
            new Detection.RejectedByCompiler(LibraryForm, ["CS9999"])
        );
        yield return new(
            "言語の版を上げると提供できなくなる",
            WithoutMigration(capability =>
                capability with
                {
                    Bands =
                    [
                        capability.Bands[0],
                        capability.Bands[1] with
                        {
                            Provision = impossible,
                        },
                    ],
                }
            ),
            [nameof(BandRules.FormsStayValidAtLaterVersions)]
        );
        yield return new(
            "実行時を上げると提供できなくなる",
            WithoutMigration(capability =>
                capability with
                {
                    Bands =
                    [
                        Whole(capability.Bands[0].Provision) with
                        {
                            Runtimes = [Runtime.NetStandard20, Runtime.Net10],
                        },
                        Whole(impossible) with
                        {
                            Runtimes = [Runtime.Net11],
                        },
                    ],
                }
            ),
            [nameof(BandRules.FormsStayValidAtLaterVersions)]
        );
    }
}
