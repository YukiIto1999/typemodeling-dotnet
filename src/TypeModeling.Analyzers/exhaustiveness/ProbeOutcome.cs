using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace TypeModeling.Analyzers.Exhaustiveness;

/// <summary>arm を足した switch 式に compiler が出した診断</summary>
/// <param name="Probe">arm を足した試験の switch 式</param>
/// <param name="Diagnostics">試験の switch 式の範囲の診断</param>
/// <param name="LeadingCount">元の arm より前に足した arm の数</param>
/// <param name="TrailingCount">元の arm より後に足した arm の数</param>
public sealed record ProbeOutcome(
    SwitchExpressionSyntax Probe,
    ImmutableArray<Diagnostic> Diagnostics,
    int LeadingCount,
    int TrailingCount
)
{
    /// <summary>網羅していない switch 式の compiler 診断の ID</summary>
    internal static ImmutableHashSet<string> NotExhaustiveIds { get; } =
        ImmutableHashSet.Create("CS8509", "CS8524", "CS8846");

    /// <summary>到達できない arm の compiler 診断の ID</summary>
    private const string UnreachableArmId = "CS8510";

    /// <summary>null を扱わない switch 式の compiler 診断の ID</summary>
    private const string NullUnhandledId = "CS8655";

    /// <summary>試験の switch 式が網羅しているかの判定</summary>
    /// <remarks>足した arm が compile できないときの網羅とみなさない扱い
    /// 理由: そのときの compiler の網羅の判定の省略の可能性</remarks>
    internal bool IsExhaustive =>
        !Diagnostics.Any(diagnostic => IsNotExhaustive(diagnostic) || IsFillerError(diagnostic));

    /// <summary>足した arm が compile できてもなお compiler が網羅でないと判定したかの真偽</summary>
    /// <remarks>足した arm が compile できない試験での値を残すとみなさない扱い
    /// 理由: 網羅の判定の欠如</remarks>
    internal bool MissesValues =>
        Diagnostics.Any(IsNotExhaustive) && !Diagnostics.Any(IsFillerError);

    /// <summary>足した arm が compile でき null の他の値を扱い null だけを残したか</summary>
    /// <remarks>nullable の警告を出さない文脈での残したとみなさない扱い
    /// 理由: その文脈での compiler の null の扱いの未検査</remarks>
    internal bool LeavesNull =>
        Diagnostics.Any(diagnostic =>
            diagnostic.Id == NullUnhandledId
            && diagnostic.Location.SourceSpan.Start == Probe.SwitchKeyword.SpanStart
        ) && !Diagnostics.Any(IsFillerError);

    /// <summary>元の arm の位置ごとの到達の可否</summary>
    /// <param name="originalArmIndex">元の switch 式での arm の位置</param>
    /// <returns>試験で到達できないと判定された場合に true</returns>
    public bool IsUnreachable(int originalArmIndex)
    {
        var pattern = Probe.Arms[LeadingCount + originalArmIndex].Pattern;
        return Diagnostics.Any(diagnostic =>
            diagnostic.Id == UnreachableArmId
            && pattern.Span.Contains(diagnostic.Location.SourceSpan)
        );
    }

    /// <summary>試験の switch 式が網羅でないことの compiler の診断かの判定</summary>
    /// <param name="diagnostic">試験の switch 式の範囲の診断</param>
    /// <returns>switch keyword に付いた網羅でないことの診断なら true</returns>
    private bool IsNotExhaustive(Diagnostic diagnostic) =>
        NotExhaustiveIds.Contains(diagnostic.Id)
        && diagnostic.Location.SourceSpan.Start == Probe.SwitchKeyword.SpanStart;

    /// <summary>足した arm の中のエラーかの判定</summary>
    /// <param name="diagnostic">試験の switch 式の範囲の診断</param>
    /// <returns>到達できないこと以外の理由で足した arm がエラーになる場合に true</returns>
    private bool IsFillerError(Diagnostic diagnostic) =>
        diagnostic.Severity == DiagnosticSeverity.Error
        && diagnostic.Id != UnreachableArmId
        && (
            ArmsSpan(0, LeadingCount) is { } leading
                && leading.Contains(diagnostic.Location.SourceSpan)
            || ArmsSpan(Probe.Arms.Count - TrailingCount, TrailingCount) is { } trailing
                && trailing.Contains(diagnostic.Location.SourceSpan)
        );

    /// <summary>続けて並ぶ arm の範囲</summary>
    /// <param name="start">最初の arm の位置</param>
    /// <param name="count">arm の数</param>
    /// <returns>arm の範囲
    /// arm が無ければ null</returns>
    private TextSpan? ArmsSpan(int start, int count) =>
        count == 0
            ? null
            : TextSpan.FromBounds(
                Probe.Arms[start].SpanStart,
                Probe.Arms[start + count - 1].Span.End
            );
}
