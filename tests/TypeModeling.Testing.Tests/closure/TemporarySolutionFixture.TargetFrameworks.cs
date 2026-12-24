namespace TypeModeling.Testing.Tests.Closure;

/// <summary>Library が複数の target framework を持つ形の fixture</summary>
internal sealed partial class TemporarySolutionFixture
{
    /// <summary>Library が複数の target framework を持つ変更
    /// SDK 11 以降では test host の net10.0 より新しい net11.0 も持つ形</summary>
    internal void UseMultiTargetedLibrary() =>
        File.WriteAllText(
            Path.Combine(RepoRoot, "Library", "Library.csproj"),
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFrameworks>net10.0</TargetFrameworks>
                <TargetFrameworks Condition="$([MSBuild]::VersionGreaterThanOrEquals('$(NETCoreSdkVersion)', '11.0'))">$(TargetFrameworks);net11.0</TargetFrameworks>
                <AssemblyName>Fixture.Library</AssemblyName>
              </PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="../../external/External.csproj" />
              </ItemGroup>
            </Project>
            """
        );

    /// <summary>Library が .NET Standard の 2 つの版だけを持つ変更
    /// netstandard から net10.0 の External を参照できないための参照の除外</summary>
    internal void UseNetStandardLibrary()
    {
        File.WriteAllText(
            Path.Combine(RepoRoot, "Library", "Library.csproj"),
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFrameworks>netstandard2.0;netstandard2.1</TargetFrameworks>
                <LangVersion>latest</LangVersion>
                <AssemblyName>Fixture.Library</AssemblyName>
              </PropertyGroup>
            </Project>
            """
        );
        File.WriteAllText(
            Path.Combine(RepoRoot, "Library", "LibraryType.cs"),
            """
            namespace Fixture.Library;

            public class LibraryType;
            """
        );
    }
}
