using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;

namespace TypeModeling.Analysis.Tests;

/// <summary>contract-generator が出す形の project の利用側の project としての solution の検査の通過</summary>
/// <remarks>生成 project は利用側の project
/// props の取り込みが届くときの通過
/// 届かないときのどこから参照されても起きる TYPMOD204 の失敗</remarks>
[NotInParallel]
[Verifies(
    typeof(AnalysisIntegrityCapabilities),
    nameof(AnalysisIntegrityCapabilities.SolutionCoverage)
)]
public sealed class GeneratedContractProjectTests
{
    /// <summary>solution に載る生成 project の props が届くときの build の成功</summary>
    [Test]
    public async Task Generated_projects_listed_in_the_solution_build_when_the_props_reach_them()
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteGeneratedContractProjects();
        fixture.WriteSolution(
            "generated/types/Contract.Types.csproj",
            "generated/provider/Contract.Provider.csproj"
        );

        var result = await fixture.BuildSolutionAsync();

        await Assert.That(result.Succeeded).IsTrue().Because(result.Describe());
    }

    /// <summary>solution に載らず載っている project が参照する生成 project の props が届くときの build の成功</summary>
    [Test]
    public async Task Generated_projects_that_a_listed_project_references_build_when_the_props_reach_them()
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteGeneratedContractProjects();
        WriteConsumerThatReferencesProvider(fixture);
        fixture.WriteSolution("consumer/Consumer.csproj");

        var result = await fixture.BuildSolutionAsync();

        await Assert.That(result.Succeeded).IsTrue().Because(result.Describe());
    }

    /// <summary>props の届かない位置に生成されて載っている project が参照する project による solution の build の TYPMOD204 の失敗</summary>
    [Test]
    public async Task Generated_projects_outside_the_props_chain_fail_when_a_listed_project_references_them()
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteGeneratedContractProjects(reached: false);
        WriteConsumerThatReferencesProvider(fixture);
        fixture.WriteSolution("consumer/Consumer.csproj");

        var result = await fixture.BuildSolutionAsync();

        await Assert.That(result.Reports("TYPMOD204")).IsTrue().Because(result.Describe());
        await Assert
            .That(
                result.Errors.Any(error =>
                    error.Contains("Contract.Provider.csproj", StringComparison.Ordinal)
                )
            )
            .IsTrue()
            .Because(result.Describe());
    }

    /// <summary>生成した Provider を参照する consumer の書き込み
    /// consumer は参照を通して届く TypeModeling の型を自分では宣言しない形</summary>
    /// <param name="fixture">書き込み先の fixture</param>
    private static void WriteConsumerThatReferencesProvider(ConsumerFixture fixture)
    {
        fixture.WriteProject(
            """<ItemGroup><ProjectReference Include="../generated/provider/Contract.Provider.csproj" /></ItemGroup>"""
        );
        fixture.WriteSource("namespace Fixture.Consumer { internal sealed class Marker; }");
    }
}
