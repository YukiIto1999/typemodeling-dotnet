using System.Diagnostics;
using TypeModeling.Testing.Host;

namespace TypeModeling.Testing.MsBuild;

/// <summary>dotnet process の実行機</summary>
internal static class DotnetProcess
{
    /// <summary>指定 timeout による dotnet process の実行</summary>
    /// <param name="workingDirectory">process の作業 directory</param>
    /// <param name="arguments">dotnet host へ渡す引数</param>
    /// <param name="timeoutMilliseconds">終了を待つ timeout</param>
    /// <param name="cancellationToken">処理中止 token</param>
    /// <returns>dotnet process の非同期完了結果</returns>
    internal static async Task<DotnetProcessResult> RunAsync(
        string workingDirectory,
        IReadOnlyList<string> arguments,
        int timeoutMilliseconds,
        CancellationToken cancellationToken
    )
    {
        var startInfo = new ProcessStartInfo(HostExecutables.Dotnet())
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        using var process = new Process { StartInfo = startInfo };
        process.Start();
        var stdoutTask = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var stderrTask = process.StandardError.ReadToEndAsync(CancellationToken.None);
        using var timeoutSource = new CancellationTokenSource(timeoutMilliseconds);
        using var linkedSource = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            timeoutSource.Token
        );
        try
        {
            await Task.WhenAll(
                    process.WaitForExitAsync(CancellationToken.None),
                    stdoutTask,
                    stderrTask
                )
                .WaitAsync(linkedSource.Token)
                .ConfigureAwait(false);
            var standardOutput = await stdoutTask.ConfigureAwait(false);
            var standardError = await stderrTask.ConfigureAwait(false);
            return new DotnetProcessResult(process.ExitCode, standardOutput, standardError);
        }
        catch (OperationCanceledException) when (linkedSource.IsCancellationRequested)
        {
            await StopAsync(process).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException(
                $"dotnet {string.Join(' ', arguments)} が {timeoutMilliseconds}ms 以内に終了しなかった"
            );
        }
        catch
        {
            await StopAsync(process).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>process の木ごとの停止と、子の終了の回収</summary>
    /// <param name="process">止める dotnet process</param>
    /// <returns>子が終了した時点で完了する task</returns>
    /// <remarks>子が起こした MSBuild の node などの孫も止め、止めた子を回収せずに残さない</remarks>
    private static async Task StopAsync(Process process)
    {
        process.Kill(entireProcessTree: true);
        await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
    }
}
