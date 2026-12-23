namespace TypeModeling.Corpus.Tests;

/// <summary>セルの判定</summary>
internal static class CellEvaluation
{
    /// <summary>セルの compile と期待との比較</summary>
    /// <param name="cell">セル</param>
    /// <returns>
    /// 失敗の説明
    /// 合格のときの null
    /// </returns>
    public static async Task<string?> Failure(Cell cell)
    {
        if (cell.Expected is CellExpectation.Chain chain)
        {
            return await MigrationEvaluation.Failure(cell, chain).ConfigureAwait(false);
        }

        var tooling =
            cell.Expected is CellExpectation.Reference ? Tooling.Language : Tooling.Library;
        var shared =
            tooling == Tooling.Language
                ? cell.Case.LanguageShared ?? cell.Case.Shared
                : cell.Case.Shared;
        var (compiled, missing) = await CellCompilation
            .Compile(
                shared + cell.Section.Text,
                cell.Section.Library,
                cell.Version,
                cell.Runtime,
                cell.Case.Enabled,
                tooling,
                cell.Nullable
            )
            .ConfigureAwait(false);
        if (compiled is null)
        {
            return missing;
        }

        return cell.Expected switch
        {
            CellExpectation.Semantics semantics => await Disagreement(
                    semantics,
                    compiled,
                    cell.Runtime,
                    tooling
                )
                .ConfigureAwait(false),
            CellExpectation.Rejected rejected => compiled.Diagnostics.Any(observed =>
                observed.IsError && rejected.Ids.Contains(observed.Id)
            )
                ? null
                : $"試行の形を {string.Join(" か ", rejected.Ids)} の error で拒否しない。観測: {Describe(compiled.Diagnostics)}",
            CellExpectation.Reported reported => compiled.Diagnostics.Any(observed =>
                observed.Id == reported.Id
            )
                ? null
                : $"試行の形を {reported.Id} が報告しない。観測: {Describe(compiled.Diagnostics)}",
            CellExpectation.Reference reference => await Disagreement(
                    reference.Expected,
                    compiled,
                    cell.Runtime,
                    tooling
                )
                .ConfigureAwait(false),
            _ => throw new InvalidOperationException($"{cell.Expected} は判定の種類でない"),
        };
    }

    /// <summary>参照の意味の期待との食い違い</summary>
    /// <param name="expected">期待</param>
    /// <param name="compiled">compile の結果</param>
    /// <param name="runtime">実行時</param>
    /// <param name="tooling">compile に TypeModeling を加えたか</param>
    /// <returns>
    /// 食い違いの説明
    /// 一致するときの null
    /// </returns>
    /// <remarks>
    /// 期待に無い観測のうち error でなく期待の許す ID の診断の比べない扱い
    /// 戻り値の期待があるときの error の有無に関わらない実行
    /// props が error に上げた compiler の診断と analyzer の error を除く emit の失敗の食い違い扱い
    /// 理由: どのセルも確かめない戻り値の期待の検出
    /// </remarks>
    public static async Task<string?> Disagreement(
        CellExpectation.Semantics expected,
        Compiled compiled,
        Specification.Runtime runtime,
        Tooling tooling
    )
    {
        var wanted = expected
            .Diagnostics.Select(expectation => expectation.Display)
            .Order(StringComparer.Ordinal)
            .ToArray();
        var remaining = wanted.ToList();
        var compared = compiled
            .Diagnostics.Where(observed =>
                remaining.Remove(observed.Display)
                || observed.IsError
                || !expected.Allowed.Contains(observed.Id)
            )
            .ToArray();
        var seen = compared
            .Select(observed => observed.Display)
            .Order(StringComparer.Ordinal)
            .ToArray();
        if (!wanted.SequenceEqual(seen, StringComparer.Ordinal))
        {
            var unexpected = compared.Where(observed =>
                !wanted.Contains(observed.Display, StringComparer.Ordinal)
            );
            var absent = wanted.Where(display => !seen.Contains(display, StringComparer.Ordinal));
            return $"診断が違う。期待に無い: {Describe(unexpected)}。出ない: [{string.Join(", ", absent)}]";
        }

        if (expected.Prints is null)
        {
            return null;
        }

        var printed = await CellCompilation.Run(compiled, runtime, tooling).ConfigureAwait(false);
        return printed == expected.Prints
            ? null
            : $"Probe.Run() が「{printed}」を返す。期待は「{expected.Prints}」";
    }

    /// <summary>診断の一覧の表記</summary>
    /// <param name="diagnostics">診断</param>
    /// <returns>表記と本文の一覧</returns>
    public static string Describe(IEnumerable<Observed> diagnostics) =>
        $"[{string.Join(", ", diagnostics.Select(observed => $"{observed.Display} ({observed.Message})"))}]";
}
