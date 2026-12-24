using System.Text.Json;

namespace TypeModeling.Testing.Closure;

/// <summary>MSBuild 評価による managed project 閉包</summary>
internal static class SolutionProjectClosureEvaluator
{
    /// <summary>推移 ProjectReference 閉包の評価</summary>
    /// <param name="repoRoot">repository root の絶対パス</param>
    /// <param name="solutionFileName">solution ファイル名</param>
    /// <param name="configuration">build configuration</param>
    /// <param name="outputRoot">隔離した build output root</param>
    /// <param name="cancellationToken">処理中止 token</param>
    /// <returns>評価済み managed project 出力の非同期取得</returns>
    internal static async Task<EvaluatedSolutionProject[]> EvaluateAsync(
        string repoRoot,
        string solutionFileName,
        string configuration,
        string outputRoot,
        CancellationToken cancellationToken
    )
    {
        var queue = new Queue<string>(
            await SolutionBuildGraph
                .SolutionProjectPathsAsync(repoRoot, solutionFileName, cancellationToken)
                .ConfigureAwait(false)
        );
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var projects = new List<EvaluatedSolutionProject>();

        while (queue.TryDequeue(out var projectPath))
        {
            projectPath = SolutionBuildGraph.NormalizeProjectPath(repoRoot, projectPath);
            if (!visited.Add(projectPath))
                continue;

            var (project, references) = await EvaluateRuntimeOutputAsync(
                    repoRoot,
                    projectPath,
                    configuration,
                    outputRoot,
                    cancellationToken
                )
                .ConfigureAwait(false);
            projects.Add(project);
            foreach (var reference in references)
                queue.Enqueue(reference);
        }

        ThrowIfDuplicateAssemblyNames(projects);
        return projects.OrderBy(project => project.ProjectPath, StringComparer.Ordinal).ToArray();
    }

    /// <summary>実行中の runtime で読む出力についての project の MSBuild 評価</summary>
    /// <remarks>
    /// runtime に最も近い target framework での評価のやり直し
    /// 理由: 複数の target framework を持つ project の外側の評価に無い TargetPath
    /// 評価の JSON の解放は値を読み終えるか読む途中で失敗した時点
    /// </remarks>
    /// <param name="repoRoot">repository root の絶対パス</param>
    /// <param name="projectPath">repository root からの project 相対パス</param>
    /// <param name="configuration">build configuration</param>
    /// <param name="outputRoot">隔離した build output root</param>
    /// <param name="cancellationToken">処理中止 token</param>
    /// <returns>runtime で読む出力と評価済み ProjectReference の絶対パスの非同期取得</returns>
    private static async Task<(
        EvaluatedSolutionProject Project,
        string[] References
    )> EvaluateRuntimeOutputAsync(
        string repoRoot,
        string projectPath,
        string configuration,
        string outputRoot,
        CancellationToken cancellationToken
    )
    {
        string targetFrameworks;
        using (
            var evaluation = await ClosureMsBuildQuery
                .EvaluateAsync(
                    repoRoot,
                    projectPath,
                    configuration,
                    outputRoot,
                    targetFramework: null,
                    cancellationToken
                )
                .ConfigureAwait(false)
        )
        {
            if (ClosureMsBuildQuery.Property(evaluation, "TargetFramework").Length > 0)
                return Read(projectPath, evaluation);

            targetFrameworks = ClosureMsBuildQuery.Property(evaluation, "TargetFrameworks");
        }

        using var nearest = await ClosureMsBuildQuery
            .EvaluateAsync(
                repoRoot,
                projectPath,
                configuration,
                outputRoot,
                RuntimeTargetFramework.Nearest(projectPath, targetFrameworks, Environment.Version),
                cancellationToken
            )
            .ConfigureAwait(false);
        return Read(projectPath, nearest);
    }

    /// <summary>評価の JSON からの runtime で読む出力と ProjectReference の読み取り</summary>
    /// <param name="projectPath">repository root からの project 相対パス</param>
    /// <param name="evaluation">target framework を一つに定めた MSBuild 評価 JSON</param>
    /// <returns>runtime で読む出力と評価済み ProjectReference の絶対パス</returns>
    private static (EvaluatedSolutionProject Project, string[] References) Read(
        string projectPath,
        JsonDocument evaluation
    ) =>
        (
            new EvaluatedSolutionProject(
                projectPath,
                ClosureMsBuildQuery.Property(evaluation, "AssemblyName"),
                ClosureMsBuildQuery.Property(evaluation, "TargetPath")
            ),
            ClosureMsBuildQuery.ProjectReferences(evaluation).ToArray()
        );

    /// <summary>AssemblyName 重複の拒否</summary>
    /// <param name="projects">評価済み managed project 出力</param>
    private static void ThrowIfDuplicateAssemblyNames(
        IReadOnlyList<EvaluatedSolutionProject> projects
    )
    {
        var duplicateAssemblyNames = projects
            .GroupBy(project => project.AssemblyName, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group =>
                $"{group.Key}: {string.Join(", ", group.Select(project => project.ProjectPath))}"
            )
            .ToArray();
        if (duplicateAssemblyNames.Length > 0)
        {
            throw new InvalidOperationException(
                "managed projectのAssemblyNameが重複している:\n  "
                    + string.Join("\n  ", duplicateAssemblyNames)
            );
        }
    }
}
