using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;

namespace TypeModeling.Analysis.Tests;

/// <summary>C# 15 の閉じた class の BCL に IsClosedTypeAttribute の無い実行時を含めた build と参照する project による閉じた class としての認識</summary>
/// <remarks>
/// netstandard2.0 の BCL に無い IsClosedTypeAttribute と CompilerFeatureRequiredAttribute
/// net10.0 の BCL に無い IsClosedTypeAttribute
/// generator がそれを internal で出さないときの閉じた class の宣言の CS0656 の失敗
/// </remarks>
[NotInParallel]
[Verifies(typeof(ClosedClassCapabilities), nameof(ClosedClassCapabilities.Polyfill))]
public sealed class ClosedClassPolyfillTests
{
    /// <summary>閉じた class の library とそれを参照する project が build する framework</summary>
    private const string Frameworks =
        "<TargetFrameworks>netstandard2.0;net10.0;net11.0</TargetFrameworks><LangVersion>15</LangVersion>";

    /// <summary>別の project の閉じた class の全ての派生を扱う switch 式の全ての framework での網羅</summary>
    [Test]
    public async Task A_switch_over_every_subtype_of_a_referenced_closed_class_is_exhaustive_for_every_framework()
    {
        using var fixture = WithClosedLibrary();
        fixture.WriteSource(
            """
            #nullable enable
            namespace Fixture.Consumer
            {
                using Fixture.Library;

                public static class Shapes
                {
                    public static string Describe(Shape shape) =>
                        shape switch
                        {
                            Circle => "circle",
                            Square => "square",
                        };
                }
            }
            """
        );

        var result = await fixture.BuildAsync();

        await Assert.That(result.Succeeded).IsTrue().Because(result.Describe());
    }

    /// <summary>別の project の閉じた class からの直接の派生の全ての framework での CS9382</summary>
    [Test]
    public async Task Deriving_from_a_referenced_closed_class_fails_for_every_framework()
    {
        using var fixture = WithClosedLibrary();
        fixture.WriteSource(
            "namespace Fixture.Consumer { public sealed class Triangle : Fixture.Library.Shape; }"
        );

        foreach (var framework in (string[])["netstandard2.0", "net10.0", "net11.0"])
        {
            var result = await fixture.BuildAsync("-f", framework);

            await Assert
                .That(result.Reports("CS9382"))
                .IsTrue()
                .Because($"{framework}: {result.Describe()}");
        }
    }

    /// <summary>閉じた class の library とそれを参照する利用側の project の書き込み</summary>
    /// <returns>利用側の source を書く前の fixture</returns>
    private static ConsumerFixture WithClosedLibrary()
    {
        var fixture = new ConsumerFixture();
        fixture.WriteFile(
            "library/Library.csproj",
            $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                {Frameworks}
                <AssemblyName>Fixture.Library</AssemblyName>
                <ImplicitUsings>disable</ImplicitUsings>
                <Nullable>enable</Nullable>
              </PropertyGroup>
            </Project>
            """
        );
        fixture.WriteFile(
            "library/Shape.cs",
            """
            namespace Fixture.Library
            {
                public closed class Shape;

                public sealed class Circle : Shape;

                public sealed class Square : Shape;
            }
            """
        );
        fixture.WriteProject(
            """
            <PropertyGroup><WarningsAsErrors>CS8509</WarningsAsErrors></PropertyGroup>
            <ItemGroup><ProjectReference Include="../library/Library.csproj" /></ItemGroup>
            """,
            Frameworks
        );
        return fixture;
    }
}
