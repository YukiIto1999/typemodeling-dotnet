using System.Runtime.Loader;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Testing.Closure;

namespace TypeModeling.Testing.Tests.Closure;

/// <summary>solution 閉包 loader の実 process 統合検証</summary>
[NotInParallel]
public sealed class SolutionClosureLoaderTests
{
    /// <summary>推移 ProjectReference solution の完全ロード</summary>
    [Test]
    public async Task A_transitive_project_reference_solution_is_built_evaluated_and_loaded()
    {
        using var fixture = new TemporarySolutionFixture();
        var scan = new SolutionClosureScan(
            fixture.RepoRoot,
            fixture.SolutionFileName,
            "Debug",
            new Dictionary<string, string>(StringComparer.Ordinal)
        );

        var closure = await SolutionClosureLoader.LoadAsync(scan, CancellationToken.None);

        // 目録と project のどちらも project path の ordinal 順の並び
        const string orderedProjectPaths =
            "../external/External.csproj, App/App.csproj, Library/Library.csproj";
        await Assert
            .That(string.Join(", ", closure.ExpectedProjectPaths))
            .IsEqualTo(orderedProjectPaths);
        await Assert
            .That(string.Join(", ", closure.Projects.Select(project => project.ProjectPath)))
            .IsEqualTo(orderedProjectPaths);
        await Assert
            .That(closure.ReflectionTypes.Select(type => type.FullName ?? type.Name))
            .IsEquivalentTo([
                "Fixture.App.AppType",
                "Fixture.External.ExternalType",
                "Fixture.Library.LibraryType",
            ]);
        await Assert
            .That(
                closure.Projects.All(project =>
                    AssemblyLoadContext.GetLoadContext(project.Assembly)
                    != AssemblyLoadContext.Default
                )
            )
            .IsTrue();
        foreach (var project in closure.Projects)
        {
            await Assert
                .That(Path.GetFullPath(project.Assembly.Location))
                .IsEqualTo(Path.GetFullPath(project.TargetPath));
            await Assert
                .That(project.Assembly.ManifestModule.ModuleVersionId)
                .IsEqualTo(project.TargetMvid);
        }
    }

    /// <summary>複数の target framework を持つ project の実行中の runtime に最も近い出力のロード</summary>
    /// <returns>複数の target framework の project のロードの検証の完了</returns>
    [Test]
    public async Task A_multi_targeted_project_is_loaded_from_the_output_nearest_to_the_running_runtime()
    {
        using var fixture = new TemporarySolutionFixture();
        fixture.UseMultiTargetedLibrary();

        var closure = await SolutionClosureLoader.LoadAsync(Scan(fixture), CancellationToken.None);

        // test host が net10.0 で走るための SDK 11 以降で net11.0 の出力があっても net10.0 の出力の読み込み
        var library = closure.Projects.Single(project =>
            project.ProjectPath == "Library/Library.csproj"
        );
        await Assert
            .That(Path.GetFileName(Path.GetDirectoryName(library.TargetPath)))
            .IsEqualTo("net10.0");
        await Assert
            .That(closure.ReflectionTypes.Select(type => type.FullName ?? type.Name))
            .IsEquivalentTo([
                "Fixture.App.AppType",
                "Fixture.External.ExternalType",
                "Fixture.Library.LibraryType",
            ]);
    }

    /// <summary>.NET Standard だけを持つ project の runtime が読める最も新しい .NET Standard の出力のロード</summary>
    /// <returns>.NET Standard の project のロードの検証の完了</returns>
    [Test]
    public async Task A_net_standard_only_project_is_loaded_from_its_highest_net_standard_output()
    {
        using var fixture = new TemporarySolutionFixture();
        fixture.UseNetStandardLibrary();

        var closure = await SolutionClosureLoader.LoadAsync(Scan(fixture), CancellationToken.None);

        var library = closure.Projects.Single(project =>
            project.ProjectPath == "Library/Library.csproj"
        );
        await Assert
            .That(Path.GetFileName(Path.GetDirectoryName(library.TargetPath)))
            .IsEqualTo("netstandard2.1");
        // 理由: netstandard の出力には compiler が合成する internal の属性型も入ること
        // fixture が宣言した型だけの比較
        await Assert
            .That(
                closure
                    .ReflectionTypes.Where(type =>
                        type.Namespace?.StartsWith("Fixture.", StringComparison.Ordinal) == true
                    )
                    .Select(type => type.FullName ?? type.Name)
            )
            .IsEquivalentTo(["Fixture.App.AppType", "Fixture.Library.LibraryType"]);
    }

    /// <summary>build より先行する静的解決不能 ProjectReference の拒否</summary>
    [Test]
    public async Task A_statically_unresolvable_project_reference_is_rejected_before_build()
    {
        using var fixture = new TemporarySolutionFixture();
        fixture.UseStaticallyUnresolvableReferenceWithBrokenBuild();
        var scan = new SolutionClosureScan(
            fixture.RepoRoot,
            fixture.SolutionFileName,
            "Debug",
            new Dictionary<string, string>(StringComparer.Ordinal)
        );

        await Assert
            .That(async () => await SolutionClosureLoader.LoadAsync(scan, CancellationToken.None))
            .ThrowsExactly<InvalidOperationException>()
            .WithMessageContaining(
                "App/App.csproj: inventoryが静的に解決できないProjectReference: $(LibraryProject)"
            );
    }

    /// <summary>build に失敗した solution の build の出力を添えた拒否</summary>
    /// <returns>build の失敗の検証の完了</returns>
    [Test]
    public async Task A_solution_whose_build_fails_is_rejected_with_the_compiler_output()
    {
        using var fixture = new TemporarySolutionFixture();
        fixture.UseSourceThatDoesNotCompile();

        var exception = await Assert
            .That(async () =>
                await SolutionClosureLoader.LoadAsync(Scan(fixture), CancellationToken.None)
            )
            .ThrowsExactly<InvalidOperationException>();

        await Assert
            .That(exception!.Message)
            .StartsWith("closed hierarchy検査用のsolution buildに失敗した。\n");
        await Assert.That(exception.Message).Contains("error CS0246");
        await Assert.That(exception.Message).Contains("MissingBase");
    }

    /// <summary>managed の project を挙げない solution の拒否</summary>
    /// <returns>空の solution の検証の完了</returns>
    [Test]
    public async Task A_solution_without_managed_projects_is_rejected()
    {
        using var fixture = new TemporarySolutionFixture();
        fixture.UseSolutionWithoutManagedProjects();

        await Assert
            .That(async () =>
                await SolutionClosureLoader.LoadAsync(Scan(fixture), CancellationToken.None)
            )
            .ThrowsExactly<InvalidOperationException>()
            .WithMessage("Fixture.slnx にmanaged .csprojがない");
    }

    /// <summary>実行中の dotnet process を止める呼び出し元の取り消し</summary>
    /// <returns>取り消しの検証の完了</returns>
    /// <remarks>時間切れと区別した取り消しの例外としての到達</remarks>
    [Test]
    public async Task Caller_cancellation_during_the_build_surfaces_as_cancellation()
    {
        using var fixture = new TemporarySolutionFixture();
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(1));

        await Assert
            .That(async () =>
                await SolutionClosureLoader.LoadAsync(Scan(fixture), cancellation.Token)
            )
            .Throws<OperationCanceledException>();
    }

    private static SolutionClosureScan Scan(TemporarySolutionFixture fixture) =>
        new(
            fixture.RepoRoot,
            fixture.SolutionFileName,
            "Debug",
            new Dictionary<string, string>(StringComparer.Ordinal)
        );

    /// <summary>contract-generator が出す形の project の Directory.Build.props の property による参照の閉包と台帳の検査による読み取り</summary>
    [Test]
    public async Task A_project_reference_through_a_property_of_Directory_Build_props_is_resolved()
    {
        using var fixture = new TemporarySolutionFixture();
        fixture.UseGeneratedContractShape();
        var excluded = new Dictionary<string, string>(StringComparer.Ordinal);
        var scan = new SolutionClosureScan(
            fixture.RepoRoot,
            fixture.SolutionFileName,
            "Debug",
            excluded
        );

        var closure = await SolutionClosureLoader.LoadAsync(scan, CancellationToken.None);

        await Assert
            .That(closure.ExpectedProjectPaths)
            .IsEquivalentTo([
                "../external/External.csproj",
                "App/App.csproj",
                "generated/provider/Contract.Provider.csproj",
                "generated/types/Contract.Types.csproj",
            ]);
        await Assert
            .That(closure.Projects.Select(project => project.ProjectPath))
            .IsEquivalentTo(closure.ExpectedProjectPaths);
        await Assert
            .That(
                SolutionClosureConformance.InventoryViolations(
                    closure,
                    await SolutionClosureConformance.RepoProjectPathsAsync(
                        fixture.RepoRoot,
                        CancellationToken.None
                    ),
                    excluded
                )
            )
            .IsEmpty();
        await Assert.That(SolutionClosureConformance.ClosedHierarchyViolations(closure)).IsEmpty();
    }
}
