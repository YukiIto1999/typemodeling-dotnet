using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;

namespace TypeModeling.Analysis.Tests;

/// <summary>Roslyn 4.14 より古いコンパイラでの build が TYPMOD205 で失敗し、4.14 では通ること</summary>
[NotInParallel]
[Verifies(typeof(AnalysisIntegrityCapabilities), nameof(AnalysisIntegrityCapabilities.SupportedCompiler))]
public sealed class SupportedCompilerTests
{
    /// <summary>Microsoft.Net.Compilers.Toolset の版のコンパイラで build する project の本体</summary>
    /// <param name="version">Microsoft.Net.Compilers.Toolset の版</param>
    /// <returns>WriteProject に渡す本体</returns>
    /// <remarks>Roslyn 4.14 は C# 13 までしか知らないので、言語の版も 13 に固定する</remarks>
    private static string ToolsetProject(string version) =>
        $"""
        <PropertyGroup>
          <RoslynCompilerType>Package</RoslynCompilerType>
          <LangVersion>13.0</LangVersion>
        </PropertyGroup>
        <ItemGroup>
          <PackageReference Include="Microsoft.Net.Compilers.Toolset" Version="{version}" PrivateAssets="all" />
        </ItemGroup>
        """;

    /// <summary>下限より古いコンパイラが build を TYPMOD205 で失敗させること</summary>
    [Test]
    public async Task A_compiler_below_the_floor_fails_the_build()
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteProject(ToolsetProject("4.13.0"));

        var result = await fixture.BuildAsync();

        await Assert.That(result.Reports("TYPMOD205")).IsTrue().Because(result.Describe());
    }

    /// <summary>下限のコンパイラで、規則に従う project が build できること</summary>
    [Test]
    public async Task The_floor_compiler_builds()
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteProject(ToolsetProject("4.14.0"));

        var result = await fixture.BuildAsync();

        await Assert.That(result.Succeeded).IsTrue().Because(result.Describe());
    }
}
