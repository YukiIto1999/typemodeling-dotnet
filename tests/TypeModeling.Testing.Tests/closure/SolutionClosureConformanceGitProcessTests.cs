using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Corpus.Tests;
using TypeModeling.Testing.Closure;
using TypeModeling.Testing.Repository;

namespace TypeModeling.Testing.Tests.Closure;

/// <summary>棚卸しが起動する git の取り消しと止め方と終わり方の実 process 検証</summary>
/// <remarks>PATH を偽の git の directory だけに差し替えるための他のテストとの並行の禁止</remarks>
[NotInParallel]
[UnsupportedOSPlatform("windows")]
public sealed partial class SolutionClosureConformanceGitProcessTests
{
    /// <summary>偽の git の起動と棚卸しの完了を待つ上限</summary>
    private static readonly TimeSpan StepTimeout = TimeSpan.FromMinutes(5);

    /// <summary>取り消しのない棚卸しの git の出力からの今ある project の返却</summary>
    /// <returns>棚卸しの検証の完了</returns>
    [Test]
    public async Task Repo_project_paths_read_the_paths_that_git_lists()
    {
        using var git = new FakeGit("printf 'src/App/App.csproj\\0src/Gone/Gone.csproj\\0'");

        var paths = await SolutionClosureConformance
            .RepoProjectPathsAsync(git.Root, CancellationToken.None)
            .WaitAsync(StepTimeout);

        await Assert.That(paths).IsEquivalentTo(["src/App/App.csproj"]);
    }

    /// <summary>取り消し済みの token での git の不起動と取り消しとしての到達</summary>
    /// <returns>起動前の取り消しの検証の完了</returns>
    [Test]
    public async Task A_canceled_token_does_not_start_git()
    {
        using var git = new FakeGit("echo started > \"$here/started\"");
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert
            .That(async () =>
                await SolutionClosureConformance.RepoProjectPathsAsync(git.Root, cancellation.Token)
            )
            .Throws<OperationCanceledException>();
        await Assert.That(File.Exists(Path.Combine(git.Bin, "started"))).IsFalse();
    }

    /// <summary>
    /// 実行中の取り消しでの git とその子の停止
    /// 子が持つ出力の pipe が閉じるまで待った後の取り消しとしての到達
    /// </summary>
    /// <returns>実行中の取り消しの検証の完了</returns>
    [Test]
    public async Task Caller_cancellation_kills_git_and_its_child_before_it_returns()
    {
        // PATH に sleep が無いので組み込みだけで回り続ける子
        // 子による git の標準出力と標準エラー出力の継承
        using var git = new FakeGit(
            """
            ( while :; do :; done ) &
            echo $! > "$here/child.pid"
            echo $$ > "$here/git.pid"
            wait
            """
        );
        using var cancellation = new CancellationTokenSource();

        var inventory = SolutionClosureConformance.RepoProjectPathsAsync(
            git.Root,
            cancellation.Token
        );
        var gitId = await git.ProcessIdAsync("git.pid", inventory);
        var childId = await git.ProcessIdAsync("child.pid", inventory);
        await cancellation.CancelAsync();

        await Assert
            .That(async () => await inventory.WaitAsync(StepTimeout))
            .Throws<OperationCanceledException>();
        // 待たずに一度だけの確認
        // 返った時点での git と pipe を持つ子の終了
        await Assert.That(Exited(gitId)).IsTrue();
        await Assert.That(Exited(childId)).IsTrue();
    }

    /// <summary>signal で止められた git の終了 code の失敗でない signal による停止としての到達</summary>
    /// <returns>signal の検証の完了</returns>
    [Test]
    public async Task A_git_killed_by_a_signal_is_reported_as_stopped_by_that_signal()
    {
        using var git = new FakeGit("kill -9 $$");

        await Assert
            .That(async () =>
                await SolutionClosureConformance.RepoProjectPathsAsync(
                    git.Root,
                    CancellationToken.None
                )
            )
            .ThrowsExactly<InvalidOperationException>()
            .WithMessageContaining(
                "git ls-files --cached --others --exclude-standard -z -- *.csproj が signal 9 で止められた"
            );
    }

    /// <summary>
    /// 上限までに終わらない git の木の停止と時間切れとしての到達
    /// 呼び出し元の取り消しとの区別
    /// </summary>
    /// <returns>時間切れの検証の完了</returns>
    [Test]
    public async Task A_git_that_does_not_finish_in_time_is_killed_and_reported_as_a_timeout()
    {
        using var git = new FakeGit(
            """
            echo $$ > "$here/git.pid"
            : > "$here/started"
            while :; do :; done
            """
        );

        var inventory = RepoFileInventory.PathsAsync(
            git.Root,
            "*.csproj",
            new TimeAfterFile(Path.Combine(git.Bin, "started")),
            CancellationToken.None
        );
        var gitId = await git.ProcessIdAsync("git.pid", inventory);

        await Assert
            .That(async () => await inventory.WaitAsync(StepTimeout))
            .ThrowsExactly<TimeoutException>();
        await Assert.That(Exited(gitId)).IsTrue();
    }

    /// <summary>git の無い directory での取り消し済みの token の directory の列挙の前の到達</summary>
    /// <returns>git の無い経路の取り消しの検証の完了</returns>
    [Test]
    public async Task A_canceled_token_is_honored_without_git()
    {
        var root = Directory.CreateTempSubdirectory("typemodeling-no-git-").FullName;
        try
        {
            var project = Path.Combine(root, "src", "App", "App.csproj");
            Directory.CreateDirectory(Path.GetDirectoryName(project)!);
            await File.WriteAllTextAsync(project, "<Project Sdk=\"Microsoft.NET.Sdk\" />");
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();

            await Assert
                .That(async () =>
                    await SolutionClosureConformance.RepoProjectPathsAsync(root, cancellation.Token)
                )
                .Throws<OperationCanceledException>();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>テストの準備の git の signal による停止の終了 code の失敗と区別した理由の返却</summary>
    /// <returns>準備の git の signal の検証の完了</returns>
    [Test]
    public async Task The_test_git_helper_reports_a_signal_apart_from_an_exit_code()
    {
        using var git = new FakeGit("kill -9 $$");

        await Assert
            .That(async () => await GitRepository.InitializeAsync(git.Root).WaitAsync(StepTimeout))
            .ThrowsExactly<InvalidOperationException>()
            .WithMessageContaining("signal 9 で止められた");
    }

    /// <summary>テストの準備の git の 0 でない終了 code の標準エラー出力つきの失敗</summary>
    /// <returns>準備の git の終了 code の検証の完了</returns>
    [Test]
    public async Task The_test_git_helper_reports_the_exit_code_with_standard_error()
    {
        using var git = new FakeGit("echo broken >&2\nexit 3");

        await Assert
            .That(async () => await GitRepository.ListFilesAsync(git.Root).WaitAsync(StepTimeout))
            .ThrowsExactly<InvalidOperationException>()
            .WithMessageContaining("broken");
    }

    /// <summary>process が終わって消えたか親の回収を待つ zombie になったかの判定</summary>
    /// <param name="processId">見る process の ID</param>
    /// <returns>終わっている場合に true</returns>
    private static bool Exited(int processId)
    {
        var stat = Path.Combine("/proc", processId.ToString(CultureInfo.InvariantCulture), "stat");
        try
        {
            var content = File.ReadAllText(stat);
            return content[(content.LastIndexOf(')') + 2)..].StartsWith('Z');
        }
        catch (IOException)
        {
            return true;
        }
    }
}
