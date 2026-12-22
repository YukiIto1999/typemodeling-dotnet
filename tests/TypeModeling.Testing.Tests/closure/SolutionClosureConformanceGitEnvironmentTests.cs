using System.Diagnostics;
using TUnit.Core;
using TypeModeling.Testing.Closure;
using TypeModeling.Testing.Host;

namespace TypeModeling.Testing.Tests.Closure;

/// <summary>呼び出し元の process の環境変数に対する、git による repo project の棚卸しの検証</summary>
/// <remarks>process の環境変数を書き換えるため、他のテストと並行させない</remarks>
[NotInParallel]
public sealed class SolutionClosureConformanceGitEnvironmentTests
{
    /// <summary>呼び出し元の GIT_ で始まる変数が別の repository を指しても、棚卸しは repoRoot の repository を読むこと</summary>
    /// <returns>git の変数の検証の完了</returns>
    [Test]
    public async Task Repo_project_paths_ignore_git_variables_of_the_calling_process()
    {
        var root = Directory.CreateTempSubdirectory("typemodeling-git-environment-").FullName;
        try
        {
            await InitializeRepositoryAsync(root);
            var project = Path.Combine(root, "src", "App", "App.csproj");
            Directory.CreateDirectory(Path.GetDirectoryName(project)!);
            await File.WriteAllTextAsync(project, "<Project Sdk=\"Microsoft.NET.Sdk\" />");
            using var gitDirectory = new EnvironmentVariableOverride(
                "GIT_DIR",
                Path.Combine(root, "missing")
            );

            await Assert
                .That(SolutionClosureConformance.RepoProjectPaths(root))
                .IsEquivalentTo(["src/App/App.csproj"]);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>PATH に git が無いときの棚卸しを、空の一覧でなく失敗にすること</summary>
    /// <returns>git の不在の検証の完了</returns>
    [Test]
    public async Task Repo_project_paths_fail_when_PATH_has_no_git()
    {
        var root = Directory.CreateTempSubdirectory("typemodeling-git-missing-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, ".git"));
            using var path = new EnvironmentVariableOverride("PATH", null);

            await Assert
                .That(() => SolutionClosureConformance.RepoProjectPaths(root))
                .ThrowsExactly<InvalidOperationException>()
                .WithMessage("PATH から git を見つけられない");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>呼び出し元の git の変数を外した git init</summary>
    /// <param name="root">repository にする directory</param>
    /// <returns>git init の完了</returns>
    private static async Task InitializeRepositoryAsync(string root)
    {
        var start = new ProcessStartInfo(HostExecutables.Git())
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
