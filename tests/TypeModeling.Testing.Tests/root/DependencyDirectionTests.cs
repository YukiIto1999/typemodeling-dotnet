using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Testing.Closure;

namespace TypeModeling.Testing.Tests;

/// <summary>src と specification の layer の project が参照してよい repository の assembly の向きの検査</summary>
/// <remarks>
/// 参照の向きの <see cref="AllowedReferences"/> だけによる宣言
/// runtime(TypeModeling)と analyzer と Testing.Host の repository の他の assembly への参照の不在
/// CodeFixes の Analyzers の診断への参照
/// Testing の Testing.Host の外部の実行ファイルの探索への参照
/// Specification の runtime の型への参照
/// csproj の ProjectReference と build した assembly の参照(props から足した参照も含む)の両方での宣言の外の参照の拒否
/// </remarks>
public sealed class DependencyDirectionTests
{
    /// <summary>repository が所有する assembly の名前の接頭辞</summary>
    private const string RepositoryAssemblyPrefix = "TypeModeling";

    /// <summary>layer の project の repository root からの相対パスと参照してよい repository の assembly</summary>
    private static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> AllowedReferences =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            ["src/TypeModeling/TypeModeling.csproj"] = Allow(),
            ["src/TypeModeling.Analyzers/TypeModeling.Analyzers.csproj"] = Allow(),
            ["src/TypeModeling.CodeFixes/TypeModeling.CodeFixes.csproj"] = Allow("TypeModeling.Analyzers"),
            ["src/TypeModeling.Testing.Host/TypeModeling.Testing.Host.csproj"] = Allow(),
            ["src/TypeModeling.Testing/TypeModeling.Testing.csproj"] = Allow("TypeModeling.Testing.Host"),
            ["specification/TypeModeling.Specification/TypeModeling.Specification.csproj"] = Allow("TypeModeling"),
        };

    /// <summary>src と specification の全ての project の参照してよい assembly の宣言</summary>
    /// <remarks>新しい layer の project の宣言を足すまでの参照の向きの検査の失敗</remarks>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Every_layer_project_declares_the_references_it_may_make()
    {
        var layers = (await SolutionClosureConformance.RepoProjectPathsAsync(RepoRoot(), CancellationToken.None))
            .Where(path => path.StartsWith("src/", StringComparison.Ordinal)
                || path.StartsWith("specification/", StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal);
        var violations = layers
            .Except(AllowedReferences.Keys, StringComparer.Ordinal)
            .Select(path => $"{path}: 参照してよい assembly の宣言が無い")
            .Concat(AllowedReferences.Keys
                .Except(layers, StringComparer.Ordinal)
                .Select(path => $"{path}: 宣言した project が repository に無い"))
            .Order(StringComparer.Ordinal);

        await Assert.That(string.Join("\n", violations)).IsEmpty();
    }

    /// <summary>layer の project の宣言した repository の assembly だけへの参照</summary>
    /// <remarks>build の出力を読むための solution の build の後の実行
    /// 失敗の出力に違反を全て並べるための一つの文字列での比較</remarks>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Layer_projects_reference_only_the_repository_assemblies_they_declare()
    {
        var repoRoot = RepoRoot();
        var violations = AllowedReferences
            .SelectMany(layer => ReferenceViolations(repoRoot, layer.Key, layer.Value))
            .Order(StringComparer.Ordinal);

        await Assert.That(string.Join("\n", violations)).IsEmpty();
    }

    /// <summary>一つの layer の project の宣言の外の参照</summary>
    /// <param name="repoRoot">repository root の絶対パス</param>
    /// <param name="projectPath">repository root からの project の相対パス</param>
    /// <param name="allowed">参照してよい repository の assembly</param>
    /// <returns>違反の表示文字列</returns>
    private static IEnumerable<string> ReferenceViolations(string repoRoot, string projectPath, IReadOnlySet<string> allowed)
    {
        var projectFile = Path.Combine(repoRoot, projectPath);
        var assemblyName = Path.GetFileNameWithoutExtension(projectPath);
        var projectReferences = XDocument.Load(projectFile)
            .Descendants("ProjectReference")
            .Select(reference => Path.GetFileNameWithoutExtension(
                ((string?)reference.Attribute("Include") ?? "").Replace('\\', '/')))
            .Where(name => !allowed.Contains(name))
            .Select(name => $"{projectPath}: ProjectReference {name} は宣言の外の参照");
        var debugOutput = Path.Combine(Path.GetDirectoryName(projectFile)!, "bin", "Debug");
        var outputs = Directory.Exists(debugOutput)
            ? Directory.GetFiles(debugOutput, assemblyName + ".dll", SearchOption.AllDirectories)
            : [];
        if (outputs.Length == 0)
        {
            return projectReferences.Append($"{projectPath}: Debug の build の出力 {assemblyName}.dll が無く、assembly の参照を読めない");
        }

        return projectReferences.Concat(outputs
            .SelectMany(output => AssemblyReferences(output)
                .Where(name => IsRepositoryAssembly(name) && !allowed.Contains(name))
                .Select(name => $"{projectPath}: {Path.GetRelativePath(repoRoot, output).Replace('\\', '/')} が宣言の外の {name} を参照する")));
    }

    /// <summary>assembly の metadata が持つ参照の名前</summary>
    /// <param name="assemblyPath">assembly の絶対パス</param>
    /// <returns>参照する assembly の名前</returns>
    private static string[] AssemblyReferences(string assemblyPath)
    {
        using var stream = File.OpenRead(assemblyPath);
        using var pe = new PEReader(stream);
        var metadata = pe.GetMetadataReader();
        return metadata.AssemblyReferences
            .Select(handle => metadata.GetString(metadata.GetAssemblyReference(handle).Name))
            .ToArray();
    }

    /// <summary>repository が所有する assembly の名前か</summary>
    /// <param name="name">assembly の名前</param>
    /// <returns>TypeModeling か TypeModeling. で始まる名前なら真</returns>
    private static bool IsRepositoryAssembly(string name) =>
        name == RepositoryAssemblyPrefix || name.StartsWith(RepositoryAssemblyPrefix + ".", StringComparison.Ordinal);

    /// <summary>参照してよい assembly の集合</summary>
    /// <param name="names">assembly の名前</param>
    /// <returns>序数比較の集合</returns>
    private static HashSet<string> Allow(params string[] names) => new(names, StringComparer.Ordinal);

    /// <summary>test source path を基準にした repository root の解決</summary>
    /// <param name="sourcePath">呼び出し元 test source の絶対 path</param>
    /// <returns>TypeModeling repository root の絶対 path</returns>
    private static string RepoRoot([CallerFilePath] string sourcePath = "")
    {
        var testsDirectory =
            Path.GetDirectoryName(sourcePath)
            ?? throw new InvalidOperationException("test source directory が見つからない");
        var repoRoot = Path.GetFullPath(Path.Combine(testsDirectory, "..", "..", ".."));
        if (File.Exists(Path.Combine(repoRoot, "src", "TypeModeling", "TypeModeling.csproj")))
        {
            return repoRoot;
        }

        throw new InvalidOperationException("TypeModeling repository root が見つからない");
    }
}
