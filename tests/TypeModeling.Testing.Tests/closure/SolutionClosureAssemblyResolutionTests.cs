using System.Runtime.InteropServices;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Testing.Closure;

namespace TypeModeling.Testing.Tests.Closure;

/// <summary>project 出力の横に置かれた project でない依存 assembly の解決の実 process 検証</summary>
[NotInParallel]
public sealed class SolutionClosureAssemblyResolutionTests
{
    /// <summary>project の出力と同じ directory に複写された依存の閉包の load context へのロード</summary>
    /// <returns>依存の解決の検証の完了</returns>
    [Test]
    public async Task A_dependency_copied_beside_the_project_outputs_is_loaded_into_the_closure_context()
    {
        using var fixture = new TemporarySolutionFixture();
        UsePrebuiltDependency(fixture, copied: true);

        var closure = await SolutionClosureLoader.LoadAsync(Scan(fixture), CancellationToken.None);

        var user = closure.ReflectionTypes.Single(type => type.FullName == "Fixture.App.FirstUser");
        await Assert.That(user.BaseType!.FullName).IsEqualTo("Fixture.Prebuilt.PrebuiltType");
        await Assert
            .That(AssemblyLoadContext.GetLoadContext(user.BaseType.Assembly))
            .IsSameReferenceAs(AssemblyLoadContext.GetLoadContext(user.Assembly));
    }

    /// <summary>出力に無い依存による型ロードの失敗の project と全 loader 例外を添えた報告</summary>
    /// <returns>型ロードの失敗の検証の完了</returns>
    [Test]
    public async Task A_dependency_missing_from_the_project_outputs_fails_with_every_loader_exception()
    {
        using var fixture = new TemporarySolutionFixture();
        UsePrebuiltDependency(fixture, copied: false);

        var exception = await Assert
            .That(async () =>
                await SolutionClosureLoader.LoadAsync(Scan(fixture), CancellationToken.None)
            )
            .ThrowsExactly<InvalidOperationException>();

        var lines = exception!.Message.Split("\n  ");
        await Assert.That(lines[0]).StartsWith("App/App.csproj (assembly Fixture.App, TargetPath ");
        await Assert
            .That(lines[0])
            .EndsWith("Fixture.App.dll) の型ロードに失敗した。LoaderExceptions:");
        await Assert.That(lines.Length).IsEqualTo(3);
        foreach (var line in lines.Skip(1))
        {
            await Assert.That(line).StartsWith("FileNotFoundException: ");
            await Assert.That(line).Contains("Fixture.Prebuilt");
        }
    }

    /// <summary>App が project でなく build 済みの dll を参照しその型から 2 つの型を派生させる変更</summary>
    /// <param name="fixture">変更する fixture</param>
    /// <param name="copied">dll を App の出力へ複写するか</param>
    private static void UsePrebuiltDependency(TemporarySolutionFixture fixture, bool copied)
    {
        var dll = Path.GetFullPath(
            Path.Combine(fixture.RepoRoot, "..", "prebuilt", "Fixture.Prebuilt.dll")
        );
        Directory.CreateDirectory(Path.GetDirectoryName(dll)!);
        var emitted = CSharpCompilation
            .Create(
                "Fixture.Prebuilt",
                [
                    CSharpSyntaxTree.ParseText(
                        "namespace Fixture.Prebuilt; public class PrebuiltType;"
                    ),
                ],
                ReferenceAssemblies(),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
            )
            .Emit(dll);
        if (!emitted.Success)
            throw new InvalidOperationException(
                string.Join(Environment.NewLine, emitted.Diagnostics)
            );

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
                <Reference Include="Fixture.Prebuilt">
                  <HintPath>../../prebuilt/Fixture.Prebuilt.dll</HintPath>
                  <Private>{(copied ? "true" : "false")}</Private>
                </Reference>
              </ItemGroup>
            </Project>
            """
        );
        fixture.WriteRepositoryFile(
            "App/PrebuiltUsers.cs",
            """
            namespace Fixture.App;

            public class FirstUser : Fixture.Prebuilt.PrebuiltType;

            public class SecondUser : Fixture.Prebuilt.PrebuiltType;
            """
        );
    }

    /// <summary>実行中の runtime と同じ target framework の参照 assembly</summary>
    /// <remarks>
    /// 理由: 実装の assembly を参照して作ると System.Private.CoreLib を参照する dll になり
    /// それを参照する SDK の build が解けないこと
    /// SDK の参照 pack での作成
    /// </remarks>
    /// <returns>runtime の横の SDK にある最も新しい参照 pack の参照 assembly</returns>
    private static IEnumerable<MetadataReference> ReferenceAssemblies()
    {
        var dotnetRoot = new DirectoryInfo(RuntimeEnvironment.GetRuntimeDirectory())
            .Parent!
            .Parent!
            .Parent!
            .FullName;
        var framework = $"net{Environment.Version.Major}.{Environment.Version.Minor}";
        var referenceDirectory = Directory
            .GetDirectories(Path.Combine(dotnetRoot, "packs", "Microsoft.NETCore.App.Ref"))
            .Where(pack => Version.TryParse(Path.GetFileName(pack), out _))
            .MaxBy(pack => Version.Parse(Path.GetFileName(pack)))!;
        return Directory
            .EnumerateFiles(Path.Combine(referenceDirectory, "ref", framework), "*.dll")
            .Select(path => MetadataReference.CreateFromFile(path));
    }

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
