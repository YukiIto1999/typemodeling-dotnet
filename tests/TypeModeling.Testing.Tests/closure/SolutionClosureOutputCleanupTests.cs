using System.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Testing.Tests.Closure;

/// <summary>solution 閉包の build 出力がそれを読む process の後に残らないことの実 process 検証</summary>
[NotInParallel]
public sealed class SolutionClosureOutputCleanupTests
{
    /// <summary>loader が build 出力を置く一時 directory の名前の接頭辞</summary>
    private const string OutputPrefix = "typemodeling-solution-closure-";

    /// <summary>子 process の終了を待つ上限(20 分)</summary>
    private static readonly TimeSpan ChildTimeout = TimeSpan.FromMinutes(20);

    /// <summary>
    /// loader を呼んだ process の終了後のその process の出力と終了した process が残した出力の消去
    /// 動いている process の出力だけが残ること
    /// </summary>
    [Test]
    public async Task Only_the_output_of_a_running_process_remains_after_a_loading_process_exits()
    {
        var tempRoot = Path.Combine(
            Path.GetTempPath(),
            "typemodeling-testing-tmpdir-" + Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(tempRoot);
        try
        {
            // どの OS でも動いている process ID にならない int.MaxValue
            Directory.CreateDirectory(
                Path.Combine(tempRoot, OutputPrefix + int.MaxValue + "-abandoned")
            );
            var running = Directory
                .CreateDirectory(
                    Path.Combine(tempRoot, OutputPrefix + Environment.ProcessId + "-running")
                )
                .FullName;

            var (exitCode, output) = await RunLoaderTestAsync(tempRoot);

            await Assert.That(exitCode).IsEqualTo(0).Because(output);
            await Assert
                .That(Directory.EnumerateDirectories(tempRoot, OutputPrefix + "*"))
                .IsEquivalentTo([running]);
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }

    /// <summary>一時 directory を差し替えた子 process での loader の統合テストの実行</summary>
    /// <param name="tempRoot">子 process の一時 directory</param>
    /// <returns>子 process の終了 code と出力</returns>
    private static async Task<(int ExitCode, string Output)> RunLoaderTestAsync(string tempRoot)
    {
        var host = Environment.ProcessPath
            ?? throw new InvalidOperationException("test host の実行 path を得られない");
        var start = new ProcessStartInfo(host)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        if (
            string.Equals(
                Path.GetFileNameWithoutExtension(host),
                "dotnet",
                StringComparison.Ordinal
            )
        )
            start.ArgumentList.Add(typeof(SolutionClosureOutputCleanupTests).Assembly.Location);
        foreach (
            var argument in (string[])
                [
                    "--treenode-filter",
                    "/*/*/SolutionClosureLoaderTests/A_transitive_project_reference_solution_is_built_evaluated_and_loaded",
                    "--no-ansi",
                    "--disable-logo",
                    "--no-progress",
                ]
        )
        {
            start.ArgumentList.Add(argument);
        }

        foreach (var variable in (string[])["TMPDIR", "TMP", "TEMP"])
            start.Environment[variable] = tempRoot;
        // 差し替えた一時 directory での process の後まで残る compiler server の不起動
        start.Environment["UseSharedCompilation"] = "false";

        using var process = Process.Start(start)
            ?? throw new InvalidOperationException("test host の子 process を開始できない");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(ChildTimeout);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        return (process.ExitCode, await stdout + await stderr);
    }
}
