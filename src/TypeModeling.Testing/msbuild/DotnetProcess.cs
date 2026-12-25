using System.Diagnostics;
using TypeModeling.Testing.Host;
using TypeModeling.Testing.Processes;

namespace TypeModeling.Testing.MsBuild;

/// <summary>dotnet process の実行機</summary>
internal static class DotnetProcess
{
    /// <summary>dotnet process の実行</summary>
    /// <param name="workingDirectory">process の作業 directory</param>
    /// <param name="arguments">dotnet host へ渡す引数</param>
    /// <param name="time"><see cref="ChildProcess.HangTimeoutMilliseconds"/> を計る時計</param>
    /// <param name="cancellationToken">処理中止 token</param>
    /// <returns>dotnet process の非同期完了結果</returns>
    /// <remarks>止め方と回収と終了の判定の拠り所: <see cref="ChildProcess"/></remarks>
    internal static Task<ChildProcessResult> RunAsync(
        string workingDirectory,
        IReadOnlyList<string> arguments,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        var startInfo = new ProcessStartInfo(HostExecutables.Dotnet())
        {
            WorkingDirectory = workingDirectory,
        };
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);
        return ChildProcess.RunAsync(
            startInfo,
            ChildProcess.HangTimeoutMilliseconds,
            time,
            cancellationToken
        );
    }
}
