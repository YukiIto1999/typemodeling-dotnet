using System.Diagnostics;
using System.Text;
using TypeModeling.Testing.Processes;

namespace TypeModeling.Testing.Tests.Closure;

/// <summary>テストが起動する本物の git の解決と準備と読み取りの git の実行</summary>
/// <remarks>
/// 製品の実行ファイルの解決に依らないテストを起動した process の PATH からの git の解決
/// PATH を差し替えるテストの差し替えの前のこの型での repository の作成
/// 起動と停止と回収の所有者: 製品と同じ <see cref="ChildProcess"/>
/// どの終了でも両方の pipe の読み取りの回収を待ってからの終了の状態の解釈
/// </remarks>
internal static class GitRepository
{
    /// <summary>テストの git の終了を待つ上限</summary>
    private const int TimeoutMilliseconds = 60_000;

    /// <summary>呼び出し元の git の変数を外した git init</summary>
    /// <param name="root">repository にする directory</param>
    /// <returns>git init の完了</returns>
    /// <exception cref="InvalidOperationException">
    /// PATH に git が無いか git init の 0 でない終了 code か signal による停止
    /// 終了 code のときの標準エラー出力の保持
    /// </exception>
    /// <exception cref="TimeoutException">1 分以内に終わらない git init</exception>
    internal static async Task InitializeAsync(string root)
    {
        var start = new ProcessStartInfo(GitPath())
        {
            WorkingDirectory = root,
            ArgumentList = { "init", "-q" },
        };
        foreach (
            var name in start
                .Environment.Keys.Where(name => name.StartsWith("GIT_", StringComparison.Ordinal))
                .ToArray()
        )
            start.Environment.Remove(name);
        await RunAsync(start, "git init").ConfigureAwait(false);
    }

    /// <summary>git ls-files が列挙する版管理の file</summary>
    /// <param name="root">repository の root</param>
    /// <returns>root からの相対の path</returns>
    /// <exception cref="InvalidOperationException">
    /// PATH に git が無いか git ls-files の 0 でない終了 code か signal による停止
    /// 終了 code のときの標準エラー出力の保持
    /// </exception>
    /// <exception cref="TimeoutException">1 分以内に終わらない git ls-files</exception>
    internal static async Task<string[]> ListFilesAsync(string root)
    {
        var start = new ProcessStartInfo(GitPath(), ["ls-files", "-z"])
        {
            WorkingDirectory = root,
            StandardOutputEncoding = Encoding.UTF8,
        };
        var output = await RunAsync(start, "git ls-files").ConfigureAwait(false);
        return output.Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>git の実行と 0 の終了 code の確認</summary>
    /// <param name="start">起動する git と引数</param>
    /// <param name="display">失敗の文言での git の表示</param>
    /// <returns>標準出力</returns>
    private static async Task<string> RunAsync(ProcessStartInfo start, string display)
    {
        var result = await ChildProcess
            .RunAsync(start, TimeoutMilliseconds, CancellationToken.None)
            .ConfigureAwait(false);
        return result.ExitCode == 0
            ? result.StandardOutput
            : throw new InvalidOperationException(
                $"{display} が終了 code {result.ExitCode} で失敗した: {result.StandardError}"
            );
    }

    /// <summary>PATH 上の git 実行ファイルの絶対パス</summary>
    /// <returns>PATH の先頭から探して最初に見つかった git</returns>
    /// <exception cref="InvalidOperationException">PATH に git が無い</exception>
    internal static string GitPath() =>
        (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(directory =>
                Path.Combine(directory, OperatingSystem.IsWindows() ? "git.exe" : "git")
            )
            .FirstOrDefault(File.Exists)
        ?? throw new InvalidOperationException("テストの PATH から git を見つけられない");
}
