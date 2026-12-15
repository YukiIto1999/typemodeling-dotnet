using System.Diagnostics;
using System.Runtime.InteropServices;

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
        var startInfo = new ProcessStartInfo(DotnetExecutable())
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
            process.Kill(entireProcessTree: true);
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException(
                $"dotnet {string.Join(' ', arguments)} が {timeoutMilliseconds}ms 以内に終了しなかった");
        }
    }

    /// <summary>dotnet host 実行パスの解決</summary>
    /// <returns>dotnet host 実行パス</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "ApiDesign",
        "RS0030:Do not use banned APIs",
        Justification = "子の dotnet を起動する host の慣習の変数で、設定の値ではない"
    )]
    private static string DotnetExecutable()
    {
        var configuredPath = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
        if (!string.IsNullOrWhiteSpace(configuredPath))
            return configuredPath;

        var runtimeDirectory = new DirectoryInfo(RuntimeEnvironment.GetRuntimeDirectory());
        var dotnetRoot = runtimeDirectory.Parent?.Parent?.Parent;
        if (dotnetRoot is not null)
        {
            var executableName = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";
            var runtimeHostPath = Path.Combine(dotnetRoot.FullName, executableName);
            if (File.Exists(runtimeHostPath))
                return runtimeHostPath;
        }

        return "dotnet";
    }
}
