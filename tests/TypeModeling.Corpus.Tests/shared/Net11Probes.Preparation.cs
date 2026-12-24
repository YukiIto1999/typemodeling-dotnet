using System.Runtime.InteropServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace TypeModeling.Corpus.Tests;

/// <summary>実行役の置き場の用意と削除と dotnet の muxer の特定</summary>
internal static partial class Net11Probes
{
    /// <summary>実行役の compile と置き場の用意</summary>
    /// <returns>実行役の置き場か置けない理由</returns>
    /// <remarks>
    /// 置き場の作成の直後からの失敗での置き場の削除
    /// 削除の失敗と元の失敗の両方の保持
    /// 用意できた置き場の <see cref="Shutdown"/> での実行役の停止と削除
    /// </remarks>
    private static (string?, string?) Prepare()
    {
        var root = Path.GetDirectoryName(DotnetPath())!;
        var frameworks = Path.Combine(root, "shared", "Microsoft.NETCore.App");
        if (
            !Directory.Exists(frameworks)
            || !Directory.EnumerateDirectories(frameworks, "11.*").Any()
        )
        {
            return (null, $"{root} に net11.0 の実行時(Microsoft.NETCore.App 11)が無い");
        }

        var compilation = CSharpCompilation.Create(
            RunnerName,
            [
                CSharpSyntaxTree.ParseText(
                    RunnerSource,
                    new CSharpParseOptions(Microsoft.CodeAnalysis.CSharp.LanguageVersion.CSharp12)
                ),
            ],
            Basic.Reference.Assemblies.Net110.References.All,
            new CSharpCompilationOptions(
                OutputKind.ConsoleApplication,
                nullableContextOptions: NullableContextOptions.Disable
            )
        );
        var directory = Directory.CreateTempSubdirectory(RunnerName).FullName;
        try
        {
            var emitted = compilation.Emit(Path.Combine(directory, $"{RunnerName}.dll"));
            if (!emitted.Success)
            {
                var reason =
                    $"net11.0 の実行役を compile できない: {string.Join(", ", emitted.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))}";
                return (
                    null,
                    DeleteDirectory(directory) is { } deletion
                        ? $"{reason} (置き場を消せない: {deletion.Message})"
                        : reason
                );
            }

            File.WriteAllText(
                Path.Combine(directory, $"{RunnerName}.runtimeconfig.json"),
                """{"runtimeOptions":{"tfm":"net11.0","framework":{"name":"Microsoft.NETCore.App","version":"11.0.0"}}}"""
            );
        }
        catch (Exception exception)
        {
            if (DeleteDirectory(directory) is { } deletion)
            {
                throw new AggregateException(exception, deletion);
            }

            throw;
        }

        return (directory, null);
    }

    /// <summary>directory の削除</summary>
    /// <param name="directory">消す directory</param>
    /// <returns>消せなかったときの失敗か消せたときの null</returns>
    private static Exception? DeleteDirectory(string directory)
    {
        try
        {
            Directory.Delete(directory, recursive: true);
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return exception;
        }
    }

    /// <summary>
    /// host を動かす dotnet の muxer
    /// 「dotnet host.dll」で動くときの host の process そのもの
    /// apphost で動くときの host の実行時の置き場の 3 つ上
    /// muxer の process を先に見る理由: nix の combinePackages での個々の SDK を指す実行時の置き場とそこから見えない 11 の実行時
    /// </summary>
    private static string DotnetPath()
    {
        var muxer = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";
        return Environment.ProcessPath is { } process && Path.GetFileName(process) == muxer
            ? process
            : Path.GetFullPath(
                Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..", muxer)
            );
    }
}
