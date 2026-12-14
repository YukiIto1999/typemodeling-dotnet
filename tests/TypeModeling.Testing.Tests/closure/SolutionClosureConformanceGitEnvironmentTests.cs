using System.Diagnostics;
using TUnit.Core;
using TypeModeling.Testing.Closure;

namespace TypeModeling.Testing.Tests.Closure;

/// <summary>呼び出し元の process の環境変数に対する、git による repo project の棚卸しの検証</summary>
/// <remarks>process の環境変数を書き換えるため、他のテストと並行させない</remarks>
[NotInParallel]
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "ApiDesign",
    "RS0030:Do not use banned APIs",
    Justification = "検証の対象が呼び出し元の process の環境変数で、設定の値ではない"
)]
public sealed class SolutionClosureConformanceGitEnvironmentTests
{
    /// <summary>呼び出し元の GIT_ で始まる変数が別の repository を指しても、棚卸しは repoRoot の repository を読むこと</summary>
    /// <returns>git の変数の検証の完了</returns>
    [Test]
    public async Task Repo_project_paths_ignore_git_variables_of_the_calling_process()
    {
        var root = Directory.CreateTempSubdirectory("typemodeling-git-environment-").FullName;
        var gitDirectory = Environment.GetEnvironmentVariable("GIT_DIR");
        try
        {
            await InitializeRepositoryAsync(root);
            var project = Path.Combine(root, "src", "App", "App.csproj");
            Directory.CreateDirectory(Path.GetDirectoryName(project)!);
            await File.WriteAllTextAsync(project, "<Project Sdk=\"Microsoft.NET.Sdk\" />");
            Environment.SetEnvironmentVariable("GIT_DIR", Path.Combine(root, "missing"));

            await Assert
                .That(SolutionClosureConformance.RepoProjectPaths(root))
                .IsEquivalentTo(["src/App/App.csproj"]);
        }
        finally
        {
            Environment.SetEnvironmentVariable("GIT_DIR", gitDirectory);
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>PATH に git が無いときの棚卸しを、空の一覧でなく失敗にすること</summary>
    /// <returns>git の不在の検証の完了</returns>
    [Test]
    public async Task Repo_project_paths_fail_when_PATH_has_no_git()
    {
        var root = Directory.CreateTempSubdirectory("typemodeling-git-missing-").FullName;
        var path = Environment.GetEnvironmentVariable("PATH");
        try
        {
            Directory.CreateDirectory(Path.Combine(root, ".git"));
            Environment.SetEnvironmentVariable("PATH", null);

            await Assert
                .That(() => SolutionClosureConformance.RepoProjectPaths(root))
                .ThrowsExactly<InvalidOperationException>()
                .WithMessage("PATH から git を見つけられない");
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", path);
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>呼び出し元の git の変数を外した git init</summary>
    /// <param name="root">repository にする directory</param>
    /// <returns>git init の完了</returns>
    private static async Task InitializeRepositoryAsync(string root)
    {
        var gitPath = (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(directory =>
                Path.Combine(directory, OperatingSystem.IsWindows() ? "git.exe" : "git")
            )
            .First(File.Exists);
        var start = new ProcessStartInfo(gitPath)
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
        await git.WaitForExitAsync();
        await Assert.That(git.ExitCode).IsEqualTo(0);
    }
}
