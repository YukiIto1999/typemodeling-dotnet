using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Testing.Closure;

namespace TypeModeling.Testing.Tests.Closure;

/// <summary>宣言された ProjectReference の graph と MSBuild が評価した閉包の突き合わせの実 process 検証</summary>
[NotInParallel]
public sealed class SolutionClosureGraphTests
{
    /// <summary>csproj に直接書いた analyzer だけを届ける参照の宣言された graph と閉包からの除外</summary>
    /// <returns>analyzer 参照の検証の完了</returns>
    [Test]
    public async Task An_analyzer_only_reference_written_in_the_project_is_not_a_closure_member()
    {
        using var fixture = new TemporarySolutionFixture();
        WriteAppWithReferences(
            fixture,
            """<ProjectReference Include="../../external/Companion.csproj" OutputItemType="Analyzer" ReferenceOutputAssembly="false" />"""
        );
        WriteExternalProject(fixture, "Companion");

        var closure = await SolutionClosureLoader.LoadAsync(Scan(fixture), CancellationToken.None);

        await Assert
            .That(closure.ExpectedProjectPaths)
            .IsEquivalentTo([
                "../external/External.csproj",
                "App/App.csproj",
                "Library/Library.csproj",
            ]);
    }

    /// <summary>宣言された graph にあって MSBuild の評価が外した project の全件の違反としての拒否</summary>
    /// <returns>ロードされない project の検証の完了</returns>
    [Test]
    public async Task Declared_projects_that_msbuild_does_not_evaluate_are_all_reported()
    {
        using var fixture = new TemporarySolutionFixture();
        WriteAppWithReferences(
            fixture,
            """<ProjectReference Include="../../external/Companion.csproj" Condition="false" />""",
            """<ProjectReference Include="../../external/Extra.csproj" Condition="false" />"""
        );
        WriteExternalProject(fixture, "Companion");
        WriteExternalProject(fixture, "Extra");

        await Assert
            .That(async () =>
                await SolutionClosureLoader.LoadAsync(Scan(fixture), CancellationToken.None)
            )
            .ThrowsExactly<InvalidOperationException>()
            .WithMessage(
                "solution の推移 ProjectReference 閉包にある全 managed project をロードすること"
                    + "(expected=5, loaded=3)。違反:\n"
                    + "  ../external/Companion.csproj: build graph project was not loaded\n"
                    + "  ../external/Extra.csproj: build graph project was not loaded"
            );
    }

    /// <summary>AssemblyName が重なる project の組の全件を挙げた拒否</summary>
    /// <returns>AssemblyName の重複の検証の完了</returns>
    [Test]
    public async Task Projects_sharing_an_assembly_name_are_all_reported()
    {
        using var fixture = new TemporarySolutionFixture();
        fixture.WriteRepositoryFile(
            fixture.SolutionFileName,
            """
            <Solution>
              <Project Path="App/App.csproj" />
              <Project Path="TwinApp/TwinApp.csproj" />
              <Project Path="TwinLibrary/TwinLibrary.csproj" />
            </Solution>
            """
        );
        fixture.WriteRepositoryFile("TwinApp/TwinApp.csproj", Project("Fixture.App"));
        fixture.WriteRepositoryFile("TwinLibrary/TwinLibrary.csproj", Project("Fixture.Library"));

        await Assert
            .That(async () =>
                await SolutionClosureLoader.LoadAsync(Scan(fixture), CancellationToken.None)
            )
            .ThrowsExactly<InvalidOperationException>()
            .WithMessage(
                "managed projectのAssemblyNameが重複している:\n"
                    + "  Fixture.App: App/App.csproj, TwinApp/TwinApp.csproj\n"
                    + "  Fixture.Library: TwinLibrary/TwinLibrary.csproj, Library/Library.csproj"
            );
    }

    /// <summary>参照の property を解くための MSBuild の評価の失敗の MSBuild の出力を添えた報告</summary>
    /// <returns>評価の失敗の検証の完了</returns>
    [Test]
    public async Task A_project_that_msbuild_cannot_evaluate_is_rejected_with_the_msbuild_output()
    {
        using var fixture = new TemporarySolutionFixture();
        fixture.UseGeneratedContractShapeWithUnevaluableTypes();

        var exception = await Assert
            .That(async () =>
                await SolutionClosureLoader.LoadAsync(Scan(fixture), CancellationToken.None)
            )
            .ThrowsExactly<InvalidOperationException>();

        await Assert
            .That(exception!.Message)
            .StartsWith("generated/types/Contract.Types.csprojのMSBuild評価に失敗した。\n");
        await Assert.That(exception.Message).Contains("MSB4019");
    }

    /// <summary>取り消し済みの token による load の solution を読む前の取り消しとしての停止</summary>
    /// <returns>取り消し済みの token の検証の完了</returns>
    [Test]
    public async Task A_load_with_an_already_cancelled_token_stops_before_reading_the_solution()
    {
        var scan = new SolutionClosureScan(
            Path.Combine(
                Path.GetTempPath(),
                "typemodeling-missing-" + Guid.NewGuid().ToString("N")
            ),
            "Missing.slnx",
            "Debug",
            new Dictionary<string, string>(StringComparer.Ordinal)
        );

        await Assert
            .That(async () =>
                await SolutionClosureLoader.LoadAsync(scan, new CancellationToken(canceled: true))
            )
            .Throws<OperationCanceledException>();
    }

    /// <summary>Library に加えて参照を持つ App の書き込み</summary>
    /// <param name="fixture">変更する fixture</param>
    /// <param name="references">App に足す ProjectReference</param>
    private static void WriteAppWithReferences(
        TemporarySolutionFixture fixture,
        params string[] references
    ) =>
        fixture.WriteRepositoryFile(
            "App/App.csproj",
            $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <AssemblyName>Fixture.App</AssemblyName>
              </PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="../Library/Library.csproj" />
                {string.Join("\n    ", references)}
              </ItemGroup>
            </Project>
            """
        );

    /// <summary>repository 外の参照を持たない project の書き込み</summary>
    /// <param name="fixture">変更する fixture</param>
    /// <param name="name">project 名</param>
    private static void WriteExternalProject(TemporarySolutionFixture fixture, string name) =>
        fixture.WriteRepositoryFile($"../external/{name}.csproj", Project("Fixture." + name));

    /// <summary>参照を持たない project の内容</summary>
    /// <param name="assemblyName">project の AssemblyName</param>
    /// <returns>csproj の内容</returns>
    private static string Project(string assemblyName) => $"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <AssemblyName>{assemblyName}</AssemblyName>
          </PropertyGroup>
        </Project>
        """;

    /// <summary>fixture の solution を走査する設定</summary>
    /// <param name="fixture">走査する fixture</param>
    /// <returns>除外のない走査の設定</returns>
    private static SolutionClosureScan Scan(TemporarySolutionFixture fixture) =>
        new(
            fixture.RepoRoot,
            fixture.SolutionFileName,
            "Debug",
            new Dictionary<string, string>(StringComparer.Ordinal)
        );
}
