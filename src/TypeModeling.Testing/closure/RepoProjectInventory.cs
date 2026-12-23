using System.Diagnostics;
using TypeModeling.Testing.Host;
using TypeModeling.Testing.Processes;

namespace TypeModeling.Testing.Closure;

/// <summary>repository が所有する C# project の棚卸し</summary>
internal static class RepoProjectInventory
{
    /// <summary>git ls-files の終了を待つ上限</summary>
    /// <remarks>loader の MSBuild の評価の上限と同じ 1 分</remarks>
    private const int GitTimeoutMilliseconds = 60_000;

    /// <summary>git の除外規則に従う project の相対パス列挙</summary>
    /// <param name="repoRoot">棚卸し対象の repository root</param>
    /// <param name="cancellationToken">処理中止 token</param>
    /// <returns>序数順の project 相対パスの非同期取得</returns>
    /// <exception cref="OperationCanceledException">呼び出し元の取り消し</exception>
    /// <exception cref="TimeoutException">1 分以内に終わらない git</exception>
    /// <remarks>
    /// 取り消しと時間切れでの git の木ごとの停止
    /// 終了と出力の読み取りの完了を待ってからの送出
    /// file system の同期の読み取りの thread pool の一つの作業への分離
    /// 作業の中の項目ごとの取り消しの確認
    /// </remarks>
    internal static Task<IReadOnlyList<string>> ProjectPathsAsync(
        string repoRoot,
        CancellationToken cancellationToken
    ) => ProjectPathsAsync(repoRoot, GitTimeoutMilliseconds, cancellationToken);

    /// <summary>git を待つ上限を与えた project の相対パス列挙</summary>
    /// <param name="repoRoot">棚卸し対象の repository root</param>
    /// <param name="gitTimeoutMilliseconds">git ls-files の終了を待つ有限の上限</param>
    /// <param name="cancellationToken">処理中止 token</param>
    /// <returns>序数順の project 相対パスの非同期取得</returns>
    /// <exception cref="OperationCanceledException">呼び出し元の取り消し</exception>
    /// <exception cref="TimeoutException">上限までに終わらない git</exception>
    /// <remarks>上限を短くして時間切れを確かめるテストの入口</remarks>
    internal static async Task<IReadOnlyList<string>> ProjectPathsAsync(
        string repoRoot,
        int gitTimeoutMilliseconds,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var fileSystemPaths = await Task.Run(
                () =>
                    IsGitRepository(repoRoot)
                        ? null
                        : FileSystemProjectPaths(repoRoot, cancellationToken),
                cancellationToken
            )
            .ConfigureAwait(false);
        if (fileSystemPaths is not null)
            return fileSystemPaths;

        var result = await ChildProcess
            .RunAsync(GitStartInfo(repoRoot), gitTimeoutMilliseconds, cancellationToken)
            .ConfigureAwait(false);
        if (result.ExitCode != 0)
            throw Failed(result.StandardError);

        return await Task.Run(
                () => ExistingPaths(repoRoot, result.StandardOutput, cancellationToken),
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>git の repository root かの判定</summary>
    /// <param name="repoRoot">棚卸し対象の directory</param>
    /// <returns>.git の directory か worktree の .git の file を持つ場合の true</returns>
    private static bool IsGitRepository(string repoRoot) =>
        File.Exists(Path.Combine(repoRoot, ".git"))
        || Directory.Exists(Path.Combine(repoRoot, ".git"));

    /// <summary>git の無い directory での build 出力と依存の置き場を除いた project の相対パス列挙</summary>
    /// <param name="repoRoot">棚卸し対象の directory</param>
    /// <param name="cancellationToken">見つけた file ごとに確かめる処理中止 token</param>
    /// <returns>序数順の project 相対パス</returns>
    private static string[] FileSystemProjectPaths(
        string repoRoot,
        CancellationToken cancellationToken
    ) =>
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
            .Select(path =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Path.GetRelativePath(repoRoot, path).Replace('\\', '/');
            })
            .Where(path =>
                !path.Split('/')
                    .Any(segment =>
                        segment is "bin" or "obj" or ".git" or "node_modules" or "StrykerOutput"
                    )
            )
            .Order(StringComparer.Ordinal)
            .ToArray();

    /// <summary>呼び出し元の git の変数を外した git ls-files の起動の設定</summary>
    /// <param name="repoRoot">棚卸し対象の repository root</param>
    /// <returns>標準出力と標準エラー出力を pipe で受ける起動の設定</returns>
    /// <remarks>呼び出し元の GIT_DIR などが別の repository を指しても repoRoot の repository を読む作り</remarks>
    private static ProcessStartInfo GitStartInfo(string repoRoot)
    {
        var start = new ProcessStartInfo(HostExecutables.Git())
        {
            WorkingDirectory = repoRoot,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (
            var name in start
                .Environment.Keys.Where(name => name.StartsWith("GIT_", StringComparison.Ordinal))
                .ToArray()
        )
            start.Environment.Remove(name);
        foreach (
            var argument in (string[])
                ["ls-files", "--cached", "--others", "--exclude-standard", "-z", "--", "*.csproj"]
        )
            start.ArgumentList.Add(argument);
        return start;
    }

    /// <summary>git ls-files の失敗</summary>
    /// <param name="standardError">git の標準エラー出力</param>
    /// <returns>git の出力を message に載せた失敗</returns>
    private static InvalidOperationException Failed(string standardError) =>
        new($"git による project 棚卸しに失敗した: {standardError}");

    /// <summary>git ls-files -z の出力からの今ある project の相対パス列挙</summary>
    /// <param name="repoRoot">棚卸し対象の repository root</param>
    /// <param name="paths">NUL で区切った相対パス</param>
    /// <param name="cancellationToken">存在の確認ごとに確かめる処理中止 token</param>
    /// <returns>序数順の project 相対パス</returns>
    /// <remarks>索引にあって作業木から消した project の数え外し</remarks>
    private static string[] ExistingPaths(
        string repoRoot,
        string paths,
        CancellationToken cancellationToken
    ) =>
        paths
            .Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Where(path =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                return File.Exists(Path.Combine(repoRoot, path));
            })
            .Order(StringComparer.Ordinal)
            .ToArray();
}
