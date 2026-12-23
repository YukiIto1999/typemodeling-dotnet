using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;

namespace TypeModeling.Analyzers.Tests;

/// <summary>仕様の catalog の診断と、実装の記述子、AnalyzerReleases の表、build の診断の一致</summary>
/// <remarks>key は「catalog:{診断の ID}」。未実装の診断は保留の台帳(verification/pending/catalog.tsv)に載せる</remarks>
public sealed class CatalogContractTests
{
    private const string Scope = "catalog:";

    /// <summary>catalog の全ての診断が、実装と release の表と一致し、実装と表の全ての ID が catalog にある</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Every_diagnostic_agrees_across_catalog_implementation_and_release_files()
    {
        var implemented = ImplementedRules.Load();
        var catalog = Catalog.Current.Diagnostics.ToDictionary(
            entry => entry.Value.Id,
            entry => entry.Value,
            StringComparer.Ordinal
        );
        var ids = catalog
            .Keys.Concat(implemented.Ids)
            .Concat(ReleaseFiles.Histories.Keys)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var failures = ids.Select(id =>
                (
                    Id: id,
                    Problems: CatalogAgreement.Problems(
                        id,
                        catalog.GetValueOrDefault(id),
                        implemented
                    )
                )
            )
            .Where(result => result.Problems.Count > 0)
            .ToDictionary(
                result => Scope + result.Id,
                result => string.Join("; ", result.Problems),
                StringComparer.Ordinal
            );

        var mismatches = Pending.Reconcile(
            Scope,
            new CheckOutcome([.. ids.Select(id => Scope + id)], failures)
        );

        await Assert.That(string.Join("\n", mismatches)).IsEmpty();
    }

    /// <summary>Shipped.md の版の節が古い順に並び、版が重ならない</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Shipped_release_sections_are_unique_and_ascending()
    {
        var versions = ReleaseFiles
            .ShippedSections.Skip(1)
            .Select(section => Version.Parse(section.Version))
            .ToArray();

        await Assert
            .That(versions)
            .IsEquivalentTo(
                versions.Distinct().Order(),
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
        await Assert.That(ReleaseFiles.ShippedSections[0].Tables).IsEmpty();
    }

    /// <summary>Unshipped.md が版の見出しを持たない</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Unshipped_release_file_has_no_version_sections() =>
        await Assert
            .That(ReleaseFiles.UnshippedSections.Select(section => section.Version))
            .IsEquivalentTo([ReleaseFiles.Unshipped]);
}
