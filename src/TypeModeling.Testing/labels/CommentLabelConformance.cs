using TypeModeling.Testing.Repository;

namespace TypeModeling.Testing.Labels;

/// <summary>日本語のコメントに対する体言止めのラベルの規約の検査</summary>
public static class CommentLabelConformance
{
    /// <summary>コメントの行のラベルの規約への違反</summary>
    /// <param name="repoRoot">検査対象 repository の絶対パス</param>
    /// <param name="excludedPaths">検査の外に置く相対パスと除外根拠</param>
    /// <param name="cancellationToken">処理中止 token</param>
    /// <returns>除外の誤りの後に相対パスと行の順で並ぶ違反一覧の非同期取得</returns>
    /// <remarks>
    /// 検査の対象は git の除外規則に従う file のうちコメントの記号を拡張子か名前で決められるもの
    /// / で終わる除外は directory の全ての file
    /// </remarks>
    /// <exception cref="InvalidOperationException">PATH に git が無いか git ls-files の失敗か signal による停止</exception>
    /// <exception cref="OperationCanceledException">
    /// 呼び出し元の取り消し
    /// git の木を止めて終了を待ってからの送出
    /// </exception>
    /// <exception cref="TimeoutException">
    /// 30 分以内に終わらない git ls-files
    /// git の木を止めて終了を待ってからの送出
    /// </exception>
    public static async Task<IReadOnlyList<string>> ViolationsAsync(
        string repoRoot,
        IReadOnlyDictionary<string, string> excludedPaths,
        CancellationToken cancellationToken
    )
    {
        var paths = await RepoFileInventory
            .PathsAsync(repoRoot, "*", cancellationToken)
            .ConfigureAwait(false);
        var violations = ExclusionViolations(paths, excludedPaths).ToList();
        foreach (var path in paths)
        {
            if (
                CommentPatterns.Of(path) is not { } comments
                || excludedPaths.Keys.Any(excluded => Covers(excluded, path))
            )
                continue;

            var text = await File.ReadAllTextAsync(Path.Combine(repoRoot, path), cancellationToken)
                .ConfigureAwait(false);
            violations.AddRange(
                from comment in CommentReader.Read(text, comments)
                let issues = string.Join(", ", LabelWording.IssuesOf(comment.Text))
                where issues.Length > 0
                select $"{path}:{comment.Line}: {comment.Text} ({issues})"
            );
        }

        return violations;
    }

    /// <summary>除外の表の誤り</summary>
    /// <param name="paths">repository の全ての file の相対パス</param>
    /// <param name="excludedPaths">検査の外に置く相対パスと除外根拠</param>
    /// <returns>除外の序数順の違反</returns>
    private static IEnumerable<string> ExclusionViolations(
        IReadOnlyList<string> paths,
        IReadOnlyDictionary<string, string> excludedPaths
    ) =>
        excludedPaths
            .Keys.Where(excluded => !paths.Any(path => Covers(excluded, path)))
            .Select(excluded =>
                $"{excluded}: exclusion is stale because it covers no file of the repo"
            )
            .Concat(
                excludedPaths
                    .Where(exclusion => string.IsNullOrWhiteSpace(exclusion.Value))
                    .Select(exclusion => $"{exclusion.Key}: exclusion has no justification")
            )
            .Order(StringComparer.Ordinal);

    /// <summary>除外が file を覆うかの判定</summary>
    /// <param name="excluded">file か / で終わる directory の相対パス</param>
    /// <param name="path">file の相対パス</param>
    /// <returns>同じ file か directory の中の file の場合の true</returns>
    private static bool Covers(string excluded, string path) =>
        excluded.EndsWith('/')
            ? path.StartsWith(excluded, StringComparison.Ordinal)
            : path == excluded;
}
