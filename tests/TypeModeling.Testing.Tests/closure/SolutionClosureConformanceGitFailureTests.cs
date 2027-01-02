using TUnit.Core;
using TypeModeling.Testing.Closure;

namespace TypeModeling.Testing.Tests.Closure;

/// <summary>git による repo project の棚卸しの失敗の検証</summary>
public sealed class SolutionClosureConformanceGitFailureTests
{
    /// <summary>git が読めない repository の棚卸しの空の一覧でない失敗</summary>
    /// <returns>git の失敗の検証の完了</returns>
    [Test]
    public async Task Repo_project_paths_fail_when_git_cannot_read_the_repository()
    {
        var root = Directory.CreateTempSubdirectory("typemodeling-broken-git-").FullName;
        try
        {
            await File.WriteAllTextAsync(
                Path.Combine(root, ".git"),
                "gitdir: " + Path.Combine(root, "missing"),
                CancellationToken.None
            );

            await Assert
                .That(async () =>
                    await SolutionClosureConformance.RepoProjectPathsAsync(
                        root,
                        CancellationToken.None
                    )
                )
                .ThrowsExactly<InvalidOperationException>()
                .WithMessageContaining("git による repository の棚卸しに失敗した: fatal:");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
