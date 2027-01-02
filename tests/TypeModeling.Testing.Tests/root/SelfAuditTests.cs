using System.Runtime.CompilerServices;
using TUnit.Core;
using TypeModeling.Testing.Closure;
using TypeModeling.Testing.Labels;

namespace TypeModeling.Testing.Tests;

/// <summary>TypeModeling library の Testing package 自己監査</summary>
[NotInParallel]
public sealed class SelfAuditTests
{
    /// <summary>TypeModeling solution 閉包と閉じた階層規約の適合</summary>
    /// <param name="cancellationToken">TUnit が渡すテストの処理中止 token</param>
    /// <returns>確認の完了</returns>
    /// <remarks>MSBuild の評価と git の待機の上限はそれぞれの入口が持つ 30 分</remarks>
    [Test]
    public async Task TypeModeling_solution_conforms_to_the_closed_hierarchy_rules(
        CancellationToken cancellationToken
    )
    {
        var repoRoot = RepoRoot();
        var excludedProjects = new Dictionary<string, string>(StringComparer.Ordinal);
        var closure = await SolutionClosureLoader.LoadAsync(
            new SolutionClosureScan(repoRoot, "TypeModeling.slnx", "Debug", excludedProjects),
            cancellationToken
        );

        RequireNoViolations(
            "TypeModeling solution の project 棚卸し",
            SolutionClosureConformance.InventoryViolations(
                closure,
                await SolutionClosureConformance.RepoProjectPathsAsync(repoRoot, cancellationToken),
                excludedProjects
            )
        );
        RequireNoViolations(
            "TypeModeling solution の閉じた階層",
            SolutionClosureConformance.ClosedHierarchyViolations(closure)
        );
    }

    /// <summary>この repository の全てのコメントのラベルの規約の適合</summary>
    /// <param name="cancellationToken">TUnit が渡すテストの処理中止 token</param>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task TypeModeling_comments_conform_to_the_label_rules(
        CancellationToken cancellationToken
    ) =>
        RequireNoViolations(
            "TypeModeling repository のコメント",
            await CommentLabelConformance.ViolationsAsync(
                RepoRoot(),
                new Dictionary<string, string>(StringComparer.Ordinal),
                cancellationToken
            )
        );

    /// <summary>test source path を基準にした repository root の解決</summary>
    /// <param name="sourcePath">呼び出し元 test source の絶対 path</param>
    /// <returns>TypeModeling repository root の絶対 path</returns>
    private static string RepoRoot([CallerFilePath] string sourcePath = "")
    {
        var testsDirectory = Path.GetDirectoryName(sourcePath)
            ?? throw new InvalidOperationException("test source directory が見つからない");
        var repoRoot = Path.GetFullPath(Path.Combine(testsDirectory, "..", "..", ".."));
        if (File.Exists(Path.Combine(repoRoot, "src", "TypeModeling", "TypeModeling.csproj")))
        {
            return repoRoot;
        }

        throw new InvalidOperationException("TypeModeling repository root が見つからない");
    }

    /// <summary>自己監査 violations の空集合検証</summary>
    /// <param name="surface">検査面の表示名</param>
    /// <param name="violations">conformance engine が返した violations</param>
    private static void RequireNoViolations(string surface, IReadOnlyList<string> violations)
    {
        if (violations.Count > 0)
        {
            throw new InvalidOperationException(
                surface + " に違反がある:\n  " + string.Join("\n  ", violations)
            );
        }
    }
}
