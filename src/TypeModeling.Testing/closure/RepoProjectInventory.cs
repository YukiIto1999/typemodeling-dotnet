using System.Diagnostics;

namespace TypeModeling.Testing.Closure;

/// <summary>repository が所有する C# project の棚卸し</summary>
internal static class RepoProjectInventory
{
    /// <summary>git の除外規則に従う project の相対パス列挙</summary>
    /// <param name="repoRoot">棚卸し対象の repository root</param>
    /// <returns>序数順の project 相対パス</returns>
    internal static IReadOnlyList<string> ProjectPaths(string repoRoot) =>
        File.Exists(Path.Combine(repoRoot, ".git"))
        || Directory.Exists(Path.Combine(repoRoot, ".git"))
            ? GitProjectPaths(repoRoot)
            : FileSystemProjectPaths(repoRoot);

    /// <summary>git の無い directory で、build 出力と依存の置き場を除いた project の相対パス列挙</summary>
    /// <param name="repoRoot">棚卸し対象の directory</param>
    /// <returns>序数順の project 相対パス</returns>
    private static string[] FileSystemProjectPaths(string repoRoot) =>
        Directory
            .EnumerateFiles(
                repoRoot,
                "*.csproj",
                new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    AttributesToSkip = FileAttributes.ReparsePoint,
                }
            )
            .Select(path => Path.GetRelativePath(repoRoot, path).Replace('\\', '/'))
            .Where(path =>
                !path.Split('/')
                    .Any(segment =>
                        segment is "bin" or "obj" or ".git" or "node_modules" or "StrykerOutput"
                    )
            )
            .Order(StringComparer.Ordinal)
            .ToArray();

    /// <summary>git が追跡するか除外されていない project の相対パス列挙</summary>
    /// <param name="repoRoot">棚卸し対象の repository root</param>
    /// <returns>序数順の project 相対パス</returns>
    private static string[] GitProjectPaths(string repoRoot)
    {
        var start = new ProcessStartInfo(GitExecutable())
        {
            WorkingDirectory = repoRoot,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (
            var name in start
                .Environment.Keys.Where(name => name.StartsWith("GIT_", StringComparison.Ordinal))
                .ToArray()
        )
            start.Environment.Remove(name);
        foreach (
            var argument in new[]
            {
                "ls-files",
                "--cached",
                "--others",
                "--exclude-standard",
                "-z",
                "--",
                "*.csproj",
            }
        )
            start.ArgumentList.Add(argument);
        using var git =
            Process.Start(start)
            ?? throw new InvalidOperationException("git による project 棚卸しを開始できない");
        var paths = git.StandardOutput.ReadToEnd();
        var error = git.StandardError.ReadToEnd();
        git.WaitForExit();
        if (git.ExitCode != 0)
            throw new InvalidOperationException($"git による project 棚卸しに失敗した: {error}");

        return paths
            .Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Where(path => File.Exists(Path.Combine(repoRoot, path)))
            .Order(StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>PATH から見つけた git の実行ファイル</summary>
    /// <returns>git の実行ファイルのパス</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "ApiDesign",
        "RS0030:Do not use banned APIs",
        Justification = "git の実行ファイルを PATH から探す。設定の値ではない"
    )]
    private static string GitExecutable() =>
        (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(directory =>
                Path.Combine(directory, OperatingSystem.IsWindows() ? "git.exe" : "git")
            )
            .FirstOrDefault(File.Exists)
        ?? throw new InvalidOperationException("PATH から git を見つけられない");
}
