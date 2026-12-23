using System.Diagnostics;
using System.Text;
using TypeModeling.Testing.Host;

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
    /// <remarks>
    /// 標準エラー出力を非同期で読みながら標準出力を読み、一方の pipe が満ちて git と互いに待つ形を避ける。
    /// 読み取りが例外で抜けたときも、git の木を止めて終了を回収してから抜ける。
    /// </remarks>
    private static string[] GitProjectPaths(string repoRoot)
    {
        var start = new ProcessStartInfo(HostExecutables.Git())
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
        var error = new StringBuilder();
        using var git = new Process { StartInfo = start };
        git.ErrorDataReceived += (_, line) =>
        {
            if (line.Data is not null)
                error.AppendLine(line.Data);
        };
        git.Start();
        string paths;
        try
        {
            git.BeginErrorReadLine();
            paths = git.StandardOutput.ReadToEnd();
            // 非同期で読む標準エラー出力の終端まで待つ
            git.WaitForExit();
        }
        catch
        {
            git.Kill(entireProcessTree: true);
            git.WaitForExit();
            throw;
        }

        if (git.ExitCode != 0)
            throw new InvalidOperationException($"git による project 棚卸しに失敗した: {error}");

        return paths
            .Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Where(path => File.Exists(Path.Combine(repoRoot, path)))
            .Order(StringComparer.Ordinal)
            .ToArray();
    }
}
