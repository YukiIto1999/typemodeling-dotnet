using System.Diagnostics;

namespace TypeModeling.Testing.Tests.Closure;

/// <summary>棚卸しの検証が準備に使う、本物の git の repository の作成</summary>
/// <remarks>
/// 製品の実行ファイルの解決には依らず、テストを起動した process の PATH から git を引く。
/// PATH を差し替えるテストは、差し替えの前にこの型で repository を作る。
/// </remarks>
internal static class GitRepository
{
    /// <summary>呼び出し元の git の変数を外した git init</summary>
    /// <param name="root">repository にする directory</param>
    /// <returns>git init の完了</returns>
    /// <exception cref="InvalidOperationException">PATH に git が無いか、git init が失敗した</exception>
    internal static async Task InitializeAsync(string root)
    {
        var start = new ProcessStartInfo(GitPath())
        {
            WorkingDirectory = root,
            ArgumentList = { "init", "-q" },
            RedirectStandardError = true,
        };
        foreach (
            var name in start
                .Environment.Keys.Where(name => name.StartsWith("GIT_", StringComparison.Ordinal))
                .ToArray()
        )
            start.Environment.Remove(name);
        using var git = Process.Start(start)!;
        var error = await git.StandardError.ReadToEndAsync();
        await git.WaitForExitAsync();
        if (git.ExitCode != 0)
            throw new InvalidOperationException("git init が失敗した: " + error);
    }

    /// <summary>PATH 上の git 実行ファイルの絶対パス</summary>
    /// <returns>PATH の先頭から探して最初に見つかった git</returns>
    /// <exception cref="InvalidOperationException">PATH に git が無い</exception>
    private static string GitPath() =>
        (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(directory => Path.Combine(directory, OperatingSystem.IsWindows() ? "git.exe" : "git"))
            .FirstOrDefault(File.Exists)
        ?? throw new InvalidOperationException("テストの PATH から git を見つけられない");
}
