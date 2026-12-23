using System.Runtime.InteropServices;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Core;

namespace TypeModeling.Corpus.Tests;

/// <summary>net11.0 で compile した probe の Probe.Run() の net11.0 の実行時の子 process での実行</summary>
/// <remarks>
/// net11.0 の framework で動く一つの実行役への probe の一つずつの受け渡しと戻り値の受け取り
/// 理由: net10.0 で動き net11.0 の framework を参照する assembly を読み込めない host
/// 実行役の probe ごとの使い捨ての load context
/// 実行役の所有者: <see cref="Gate"/> を持つ呼び出し
/// 答えない実行役と終わった実行役の停止と回収と次の probe での起こし直し
/// </remarks>
internal static partial class Net11Probes
{
    /// <summary>実行役の assembly の名前</summary>
    private const string RunnerName = "typemodeling-corpus-probe-runner";

    /// <summary>一つの probe の受け渡しから戻り値までの上限</summary>
    private static readonly TimeSpan ProbeLimit = TimeSpan.FromMinutes(1);

    /// <summary>実行役の排他</summary>
    private static readonly SemaphoreSlim Gate = new(1, 1);

    /// <summary>実行役の置き場か置けない理由</summary>
    private static readonly Lazy<(string? Directory, string? Missing)> Runner = new(Prepare);

    /// <summary>動いている実行役</summary>
    /// <remarks><see cref="Gate"/> の中だけでの読み書き</remarks>
    private static Net11ProbeRunner? _runner;

    /// <summary>probe の file の名前の通し番号</summary>
    private static int _sequence;

    /// <summary>probe の net11.0 の実行時での実行</summary>
    /// <param name="probe">probe の image</param>
    /// <param name="library">
    /// probe が参照する assembly「Library」の image
    /// 参照しないときの null
    /// </param>
    /// <param name="typeModelingDirectory">
    /// TypeModeling の net11.0 の build の置き場
    /// 参照しないときの null
    /// </param>
    /// <returns>Probe.Run() の戻り値か実行できない理由</returns>
    public static Task<string> Run(byte[] probe, byte[]? library, string? typeModelingDirectory) =>
        Run(probe, library, typeModelingDirectory, ProbeLimit);

    /// <summary>上限を与えた probe の net11.0 の実行時での実行</summary>
    /// <param name="probe">probe の image</param>
    /// <param name="library">probe が参照する assembly「Library」の image か null</param>
    /// <param name="typeModelingDirectory">TypeModeling の net11.0 の build の置き場か null</param>
    /// <param name="limit">受け渡しから戻り値までの上限</param>
    /// <returns>Probe.Run() の戻り値か実行できない理由</returns>
    /// <exception cref="AggregateException">probe の file の削除の失敗と元の失敗の両方</exception>
    /// <remarks>
    /// 上限の超過と実行役の終了での実行役の停止と回収
    /// 理由の文言への実行役の標準エラー出力の末尾の保持
    /// </remarks>
    internal static async Task<string> Run(byte[] probe, byte[]? library, string? typeModelingDirectory, TimeSpan limit)
    {
        if (Runner.Value is not (Directory: { } directory, _))
        {
            return $"({Runner.Value.Missing})";
        }

        var name = Path.Combine(directory, $"probe-{Interlocked.Increment(ref _sequence)}");
        string result;
        try
        {
            await File.WriteAllBytesAsync($"{name}.dll", probe).ConfigureAwait(false);
            if (library is not null)
            {
                await File.WriteAllBytesAsync($"{name}.library.dll", library).ConfigureAwait(false);
            }

            result = await Exchange(
                directory,
                $"{name}.dll\t{typeModelingDirectory}\t{(library is null ? "" : $"{name}.library.dll")}",
                limit).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            var deletions = Deleted($"{name}.dll", $"{name}.library.dll");
            if (deletions.Count > 0)
            {
                deletions.Insert(0, exception);
                throw new AggregateException(deletions);
            }

            throw;
        }

        var leftovers = Deleted($"{name}.dll", $"{name}.library.dll");
        return leftovers.Count == 0 ? result : throw new AggregateException(leftovers);
    }

    /// <summary>実行役への一つの probe の受け渡しと戻り値の受け取り</summary>
    /// <param name="directory">実行役の置き場</param>
    /// <param name="request">probe と参照の path の一行</param>
    /// <param name="limit">受け渡しから戻り値までの上限</param>
    /// <returns>Probe.Run() の戻り値か実行役が答えなかった理由</returns>
    private static async Task<string> Exchange(string directory, string request, TimeSpan limit)
    {
        await Gate.WaitAsync().ConfigureAwait(false);
        try
        {
            _runner ??= Net11ProbeRunner.Start(DotnetPath(), Path.Combine(directory, $"{RunnerName}.dll"));
            string? line;
            try
            {
                line = await _runner.Exchange(request, limit).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                return $"(net11.0 の実行役が {limit} 以内に答えなかった: {await StopRunner().ConfigureAwait(false)})";
            }

            return line is not null
                ? Encoding.UTF8.GetString(Convert.FromBase64String(line))
                : $"(net11.0 の実行役が終わった: {await StopRunner().ConfigureAwait(false)})";
        }
        finally
        {
            Gate.Release();
        }
    }

    /// <summary>実行役の停止と回収と置き場の削除</summary>
    /// <returns>停止と削除の完了</returns>
    /// <exception cref="AggregateException">停止と回収の段の失敗と置き場の削除の失敗の全て</exception>
    /// <remarks>assembly の全ての検査の後の一度だけの呼び出し</remarks>
    [After(Assembly)]
    public static async Task Shutdown()
    {
        if (!Runner.IsValueCreated || Runner.Value.Directory is not { } directory)
        {
            return;
        }

        var failures = new List<Exception>();
        await Gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_runner is not null)
            {
                await StopRunner().ConfigureAwait(false);
            }
        }
        catch (AggregateException exception)
        {
            failures.AddRange(exception.InnerExceptions);
        }
        finally
        {
            Gate.Release();
        }

        if (DeleteDirectory(directory) is { } deletion)
        {
            failures.Add(deletion);
        }

        if (failures.Count > 0)
        {
            throw new AggregateException(failures);
        }
    }

    /// <summary>動いている実行役の停止と回収と所有の解除</summary>
    /// <returns>実行役の標準エラー出力の末尾</returns>
    /// <remarks><see cref="Gate"/> の中だけでの呼び出し</remarks>
    private static async Task<string> StopRunner()
    {
        var runner = _runner!;
        _runner = null;
        return await runner.Stop().ConfigureAwait(false);
    }

    /// <summary>file の削除</summary>
    /// <param name="paths">消す file</param>
    /// <returns>消せなかった file ごとの失敗</returns>
    private static List<Exception> Deleted(params string[] paths)
    {
        var failures = new List<Exception>();
        foreach (var path in paths)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                failures.Add(exception);
            }
        }

        return failures;
    }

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
        if (!Directory.Exists(frameworks) || !Directory.EnumerateDirectories(frameworks, "11.*").Any())
        {
            return (null, $"{root} に net11.0 の実行時(Microsoft.NETCore.App 11)が無い");
        }

        var compilation = CSharpCompilation.Create(
            RunnerName,
            [CSharpSyntaxTree.ParseText(RunnerSource, new CSharpParseOptions(Microsoft.CodeAnalysis.CSharp.LanguageVersion.CSharp12))],
            Basic.Reference.Assemblies.Net110.References.All,
            new CSharpCompilationOptions(OutputKind.ConsoleApplication, nullableContextOptions: NullableContextOptions.Disable)
        );
        var directory = Directory.CreateTempSubdirectory(RunnerName).FullName;
        try
        {
            var emitted = compilation.Emit(Path.Combine(directory, $"{RunnerName}.dll"));
            if (!emitted.Success)
            {
                var reason = $"net11.0 の実行役を compile できない: {string.Join(", ", emitted.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))}";
                return (null, DeleteDirectory(directory) is { } deletion ? $"{reason} (置き場を消せない: {deletion.Message})" : reason);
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
            : Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..", muxer));
    }
}
