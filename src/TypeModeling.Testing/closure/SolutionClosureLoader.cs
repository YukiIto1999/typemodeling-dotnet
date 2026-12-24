namespace TypeModeling.Testing.Closure;

/// <summary>solution の推移 ProjectReference 閉包の loader</summary>
public static class SolutionClosureLoader
{
    /// <summary>solution build 成果物に基づく推移 ProjectReference 閉包のロード</summary>
    /// <param name="scan">solution 閉包検査の宣言</param>
    /// <param name="cancellationToken">処理中止 token</param>
    /// <returns>静的 project 目録を含むロード済み CLR 閉包の非同期取得</returns>
    /// <exception cref="OperationCanceledException">処理中止 token の取消</exception>
    /// <exception cref="InvalidOperationException">
    /// restore・build・MSBuild 評価・型ロードの失敗
    /// 置き換えられない ProjectReference
    /// AssemblyName の重複
    /// 宣言された閉包とロード結果の食い違い
    /// 原因の出力を message に持たせた停止
    /// 理由: 呼び出し側が回復できず検査を続けられないこと
    /// </exception>
    /// <exception cref="TimeoutException">
    /// 30 分以内に終わらない restore か build
    /// 1 分以内に終わらない MSBuild の評価
    /// dotnet の process の木の停止の後の送出
    /// </exception>
    public static async Task<LoadedSolutionClosure> LoadAsync(
        SolutionClosureScan scan,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var repoRoot = Path.GetFullPath(scan.RepoRoot);
        var expectedProjectPaths = await SolutionBuildGraph
            .DeclaredProjectPathsAsync(
                repoRoot,
                scan.SolutionFileName,
                scan.Configuration,
                cancellationToken
            )
            .ConfigureAwait(false);
        var outputRoot = SolutionOutputRoot.Create();
        await SolutionBuilder
            .EnsureRestoredAsync(
                repoRoot,
                scan.SolutionFileName,
                expectedProjectPaths,
                cancellationToken
            )
            .ConfigureAwait(false);
        await SolutionBuilder
            .BuildAsync(
                repoRoot,
                scan.SolutionFileName,
                scan.Configuration,
                outputRoot,
                cancellationToken
            )
            .ConfigureAwait(false);
        var evaluatedProjects = await SolutionProjectClosureEvaluator
            .EvaluateAsync(
                repoRoot,
                scan.SolutionFileName,
                scan.Configuration,
                outputRoot,
                cancellationToken
            )
            .ConfigureAwait(false);
        var projects = SolutionAssemblyLoader.LoadProjects(evaluatedProjects);
        var reflectionTypes = SolutionAssemblyLoader.GetReflectionTypes(projects);
        var closure = new LoadedSolutionClosure(expectedProjectPaths, projects, reflectionTypes);
        LoadedSolutionClosureValidator.Validate(closure);
        return closure;
    }
}
