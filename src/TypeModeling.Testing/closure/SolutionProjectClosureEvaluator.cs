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
        CancellationToken cancellationToken)
    {
        var queue = new Queue<string>(
            SolutionBuildGraph.SolutionProjectPaths(repoRoot, solutionFileName));
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var projects = new List<EvaluatedSolutionProject>();

        while (queue.TryDequeue(out var projectPath))
        {
            projectPath = SolutionBuildGraph.NormalizeProjectPath(repoRoot, projectPath);
            if (!visited.Add(projectPath))
                continue;

            using var evaluation = await EvaluateRuntimeOutputAsync(
                    repoRoot,
                    projectPath,
                    configuration,
                    outputRoot,
                    cancellationToken)
                .ConfigureAwait(false);
            projects.Add(new EvaluatedSolutionProject(
                projectPath,
                ClosureMsBuildQuery.Property(evaluation, "AssemblyName"),
                ClosureMsBuildQuery.Property(evaluation, "TargetPath")));
            foreach (var reference in ClosureMsBuildQuery.ProjectReferences(evaluation))
                queue.Enqueue(reference);
        }

        ThrowIfDuplicateAssemblyNames(projects);
        return projects
            .OrderBy(project => project.ProjectPath, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>実行中の runtime で読む出力についての project の MSBuild 評価</summary>
    /// <remarks>
    /// 複数の target framework を持つ project の外側の評価には TargetPath が無いので、
    /// runtime に最も近い target framework で評価し直す。
    /// </remarks>
    /// <param name="repoRoot">repository root の絶対パス</param>
    /// <param name="projectPath">repository root からの project 相対パス</param>
    /// <param name="configuration">build configuration</param>
    /// <param name="outputRoot">隔離した build output root</param>
    /// <param name="cancellationToken">処理中止 token</param>
    /// <returns>runtime で読む出力の MSBuild 評価 JSON の非同期取得</returns>
    private static async Task<JsonDocument> EvaluateRuntimeOutputAsync(
        string repoRoot,
        string projectPath,
        string configuration,
        string outputRoot,
        CancellationToken cancellationToken)
    {
        var evaluation = await ClosureMsBuildQuery.EvaluateAsync(
                repoRoot,
                projectPath,
                configuration,
                outputRoot,
                targetFramework: null,
                cancellationToken)
            .ConfigureAwait(false);
        if (ClosureMsBuildQuery.Property(evaluation, "TargetFramework").Length > 0)
            return evaluation;

        var targetFrameworks = ClosureMsBuildQuery.Property(evaluation, "TargetFrameworks");
        evaluation.Dispose();
        return await ClosureMsBuildQuery.EvaluateAsync(
                repoRoot,
                projectPath,
                configuration,
                outputRoot,
                RuntimeTargetFramework.Nearest(projectPath, targetFrameworks, Environment.Version),
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>AssemblyName 重複の拒否</summary>
    /// <param name="projects">評価済み managed project 出力</param>
    private static void ThrowIfDuplicateAssemblyNames(
        IReadOnlyList<EvaluatedSolutionProject> projects)
    {
        var duplicateAssemblyNames = projects
            .GroupBy(project => project.AssemblyName, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group =>
                $"{group.Key}: {string.Join(", ", group.Select(project => project.ProjectPath))}")
            .ToArray();
        if (duplicateAssemblyNames.Length > 0)
        {
            throw new InvalidOperationException(
                "managed projectのAssemblyNameが重複している:\n  " +
                string.Join("\n  ", duplicateAssemblyNames));
        }
    }
}
