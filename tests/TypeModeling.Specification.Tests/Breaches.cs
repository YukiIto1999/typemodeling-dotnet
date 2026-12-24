using TypeModeling.Specification;

namespace TypeModeling.Specification.Tests;

/// <summary>規則を破る仕様とそれを報告するはずの規則</summary>
/// <param name="Name">破り方</param>
/// <param name="Model">仕様</param>
/// <param name="Rules">報告するはずの規則の全て</param>
public sealed record Breach(string Name, SpecificationModel Model, IReadOnlyList<string> Rules)
{
    /// <inheritdoc/>
    public override string ToString() => Name;
}

/// <summary>規則ごとの破り方</summary>
internal static partial class Breaches
{
    /// <summary>全ての破り方</summary>
    public static IEnumerable<Breach> All =>
        Catalog()
            .Concat(Bands())
            .Concat(Explanations())
            .Concat(Detections())
            .Concat(Migrations())
            .Concat(MigrationExclusions())
            .Concat(Diagnostics())
            .Concat(Sections());
}
