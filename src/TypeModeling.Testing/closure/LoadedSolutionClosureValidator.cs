namespace TypeModeling.Testing.Closure;

/// <summary>ロード済み solution 閉包の事後条件</summary>
internal static class LoadedSolutionClosureValidator
{
    /// <summary>solution 閉包のロード結果検証</summary>
    /// <param name="closure">solution 閉包のロード結果</param>
    internal static void Validate(LoadedSolutionClosure closure)
    {
        var expectedProjectPaths = closure.ExpectedProjectPaths.ToHashSet(StringComparer.Ordinal);
        var loadedProjectPaths = closure
            .Projects.Select(project => project.ProjectPath)
            .ToHashSet(StringComparer.Ordinal);
        var inventoryViolations = expectedProjectPaths
            .Except(loadedProjectPaths, StringComparer.Ordinal)
            .Select(projectPath => $"{projectPath}: build graph project was not loaded")
            .Concat(
                loadedProjectPaths
                    .Except(expectedProjectPaths, StringComparer.Ordinal)
                    .Select(projectPath =>
                        $"{projectPath}: loaded project is absent from the declared build graph"
                    )
            );
        var violations = inventoryViolations.Order(StringComparer.Ordinal).ToArray();
        if (violations.Length > 0)
        {
            throw new InvalidOperationException(
                "solution の推移 ProjectReference 閉包にある全 managed project をロードすること"
                    + $"(expected={expectedProjectPaths.Count}, loaded={loadedProjectPaths.Count})。違反:\n  "
                    + string.Join("\n  ", violations)
            );
        }
    }
}
