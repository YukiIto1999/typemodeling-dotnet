using System.Runtime.Versioning;
using TUnit.Core;
using TypeModeling.Testing.Closure;

namespace TypeModeling.Testing.Tests.Closure;

/// <summary>呼び出し元の process の環境変数に対する git による repo project の棚卸しの検証</summary>
/// <remarks>process の環境変数を書き換えるための他のテストとの並行の禁止</remarks>
[NotInParallel]
public sealed class SolutionClosureConformanceGitEnvironmentTests
{
    /// <summary>棚卸しが終わるまで待つ上限</summary>
    private static readonly TimeSpan InventoryTimeout = TimeSpan.FromSeconds(30);

    /// <summary>呼び出し元の GIT_ で始まる変数が別の repository を指しても棚卸しが repoRoot の repository を読むこと</summary>
    /// <returns>git の変数の検証の完了</returns>
    [Test]
    public async Task Repo_project_paths_ignore_git_variables_of_the_calling_process()
    {
        var root = Directory.CreateTempSubdirectory("typemodeling-git-environment-").FullName;
        try
        {
            await GitRepository.InitializeAsync(root);
            var project = Path.Combine(root, "src", "App", "App.csproj");
            Directory.CreateDirectory(Path.GetDirectoryName(project)!);
            await File.WriteAllTextAsync(project, "<Project Sdk=\"Microsoft.NET.Sdk\" />");
            using var gitDirectory = new EnvironmentVariableOverride(
                "GIT_DIR",
                Path.Combine(root, "missing")
            );

            await Assert
                .That(
                    await SolutionClosureConformance.RepoProjectPathsAsync(
                        root,
                        CancellationToken.None
                    )
                )
                .IsEquivalentTo(["src/App/App.csproj"]);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>PATH に git が無いときの棚卸しの空の一覧でない失敗</summary>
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
                .That(async () =>
                    await SolutionClosureConformance.RepoProjectPathsAsync(
                        root,
                        CancellationToken.None
                    )
                )
                .ThrowsExactly<InvalidOperationException>()
                .WithMessage("PATH から git を見つけられない");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>git が標準エラー出力へ pipe の容量を超えて書いてから標準出力を書くときの棚卸しの期限内の終了</summary>
    /// <returns>出力の読み方の検証の完了</returns>
    [Test]
    [UnsupportedOSPlatform("windows")]
    public async Task Repo_project_paths_finish_when_git_fills_the_error_pipe_before_writing_paths()
    {
        var root = Directory.CreateTempSubdirectory("typemodeling-git-stderr-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, ".git"));
            var project = Path.Combine(root, "src", "App", "App.csproj");
            Directory.CreateDirectory(Path.GetDirectoryName(project)!);
            await File.WriteAllTextAsync(project, "<Project Sdk=\"Microsoft.NET.Sdk\" />");
            var fakeBin = Directory.CreateDirectory(Path.Combine(root, "fake-bin")).FullName;
            var fakeGit = Path.Combine(fakeBin, "git");
            // 64 byte の行を 16384 行で計 1 MiB の標準エラー出力への書き込み
            // shell の組み込みだけで動き PATH を引かない形
            await File.WriteAllTextAsync(
                fakeGit,
                """
                #!/bin/sh
                line=0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcde
                i=0
                while [ "$i" -lt 16384 ]; do
                  echo "$line" >&2
                  i=$((i + 1))
                done
                printf 'src/App/App.csproj\0'
                """
            );
            File.SetUnixFileMode(
                fakeGit,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
            );
            using var path = new EnvironmentVariableOverride("PATH", fakeBin);

            // 時間内に終わらないときの WaitAsync による TimeoutException の失敗
            var inventory = await SolutionClosureConformance
                .RepoProjectPathsAsync(root, CancellationToken.None)
                .WaitAsync(InventoryTimeout);

            await Assert.That(inventory).IsEquivalentTo(["src/App/App.csproj"]);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
