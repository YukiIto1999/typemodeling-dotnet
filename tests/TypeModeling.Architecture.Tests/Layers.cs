using System.Reflection;
using System.Runtime.CompilerServices;
using ArchUnitNET.Loader;
using ArchModel = ArchUnitNET.Domain.Architecture;

namespace TypeModeling.Architecture.Tests;

/// <summary>src と specification の layer の project と参照してよい repository の assembly の宣言</summary>
/// <remarks>
/// 参照の向きの宣言はこの表だけ
/// runtime(TypeModeling)と analyzer と Testing.Host の repository の他の assembly への参照の不在
/// CodeFixes の Analyzers の診断への参照
/// Testing の Testing.Host の外部の実行ファイルの探索への参照
/// Specification の runtime の型への参照
/// </remarks>
internal static class Layers
{
    /// <summary>全ての layer の project</summary>
    public static readonly IReadOnlyList<Layer> All =
    [
        new("src/TypeModeling/TypeModeling.csproj"),
        new("src/TypeModeling.Analyzers/TypeModeling.Analyzers.csproj"),
        new("src/TypeModeling.CodeFixes/TypeModeling.CodeFixes.csproj", "TypeModeling.Analyzers"),
        new("src/TypeModeling.Testing.Host/TypeModeling.Testing.Host.csproj"),
        new("src/TypeModeling.Testing/TypeModeling.Testing.csproj", "TypeModeling.Testing.Host"),
        new(
            "specification/TypeModeling.Specification/TypeModeling.Specification.csproj",
            "TypeModeling"
        ),
    ];

    /// <summary>全ての layer の assembly を読んだ ArchUnitNET の architecture</summary>
    public static readonly ArchModel Architecture = new ArchLoader()
        .LoadAssemblies([.. All.Select(layer => layer.Assembly)])
        .Build();

    /// <summary>名前の layer</summary>
    /// <param name="assemblyName">layer の assembly の名前</param>
    /// <returns>その名前の assembly を出力する layer</returns>
    public static Layer Named(string assemblyName) =>
        All.Single(layer => layer.AssemblyName == assemblyName);

    /// <summary>test source path を基準にした repository root の解決</summary>
    /// <param name="sourcePath">呼び出し元 test source の絶対 path</param>
    /// <returns>TypeModeling repository root の絶対 path</returns>
    public static string RepoRoot([CallerFilePath] string sourcePath = "")
    {
        var repoRoot = Path.GetFullPath(
            Path.Combine(Path.GetDirectoryName(sourcePath) ?? "", "..", "..")
        );
        return File.Exists(Path.Combine(repoRoot, "TypeModeling.slnx"))
            ? repoRoot
            : throw new InvalidOperationException($"{repoRoot} に TypeModeling.slnx が無い");
    }
}

/// <summary>layer の一つの project と参照してよい repository の assembly</summary>
/// <param name="ProjectPath">repository root からの project の相対パス</param>
/// <param name="MayReference">参照してよい repository の assembly の名前</param>
internal sealed record Layer(string ProjectPath, params string[] MayReference)
{
    /// <summary>project の出力する assembly の名前</summary>
    public string AssemblyName => Path.GetFileNameWithoutExtension(ProjectPath);

    /// <summary>テストの出力に置いた project の assembly</summary>
    public Assembly Assembly => Assembly.Load(AssemblyName);
}
