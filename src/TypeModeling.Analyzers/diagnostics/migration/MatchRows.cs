using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>照合の構文が上から順に試す一つの行</summary>
/// <param name="Matcher">値に当てる pattern か定数の operation
/// 全ての値に当たる default なら null</param>
/// <param name="Guarded">when を持つなら true</param>
internal sealed record MatchRow(IOperation? Matcher, bool Guarded)
{
    /// <summary>行が当たる値の範囲</summary>
    /// <param name="value">照合する値の種類</param>
    /// <param name="compilation">型の変換を調べる compilation</param>
    /// <returns>when を除いた pattern か定数が当たる範囲</returns>
    internal PatternFit Fit(ValueKind value, Compilation compilation) =>
        Matcher switch
        {
            null => PatternFit.Always,
            IPatternOperation pattern => PatternFits.Of(pattern, value, compilation),
            _ => PatternFits.OfConstant(Matcher, value, compilation),
        };
}

/// <summary>照合の構文の行が当たる値の判定</summary>
/// <remarks>
/// C# 15 の compiler の扱い: union への照合での Value の値の case 型の値と null への限定
/// 理由: 全ての case と null の後の object への照合で到達できた行の到達できない行への変化
/// </remarks>
internal static class MatchRows
{
    /// <summary>照合の構文の行</summary>
    /// <param name="node">switch 式・switch 文・is の pattern</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>arm かラベルか is の pattern の行
    /// default のラベルは位置に関わらず最後</returns>
    internal static ImmutableArray<MatchRow> Of(
        SyntaxNode node,
        SemanticModel model,
        CancellationToken cancellationToken
    ) =>
        node switch
        {
            SwitchExpressionSyntax switchExpression =>
            [
                .. switchExpression.Arms.Select(arm => Row(arm, model, cancellationToken)),
            ],
            SwitchStatementSyntax switchStatement =>
            [
                .. Of(switchStatement.Sections, model, cancellationToken)
                    .OrderBy(row => row.Matcher is null),
            ],
            IsPatternExpressionSyntax isPattern => [Row(isPattern, model, cancellationToken)],
            _ => [],
        };

    /// <summary>switch 文の節のラベルの行</summary>
    /// <param name="sections">switch 文の節</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>ラベルの順の行</returns>
    internal static IEnumerable<MatchRow> Of(
        IEnumerable<SwitchSectionSyntax> sections,
        SemanticModel model,
        CancellationToken cancellationToken
    ) =>
        sections
            .SelectMany(section => section.Labels)
            .Select(label => Row(label, model, cancellationToken));

    /// <summary>照合の構文の default でない行</summary>
    /// <param name="node">switch 式・switch 文・is の pattern</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>arm か case のラベルか is の pattern の行</returns>
    internal static ImmutableArray<MatchRow> WithoutDefault(
        SyntaxNode node,
        SemanticModel model,
        CancellationToken cancellationToken
    ) => [.. Of(node, model, cancellationToken).Where(row => row.Matcher is not null)];

    /// <summary>arm の行</summary>
    /// <param name="node">arm かラベルか is の pattern</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>operation の pattern か定数の行</returns>
    internal static MatchRow Row(
        SyntaxNode node,
        SemanticModel model,
        CancellationToken cancellationToken
    ) =>
        model.GetOperation(node, cancellationToken) switch
        {
            ISwitchExpressionArmOperation arm => new MatchRow(arm.Pattern, arm.Guard is not null),
            IPatternCaseClauseOperation label => new MatchRow(
                label.Pattern,
                label.Guard is not null
            ),
            ISingleValueCaseClauseOperation label => new MatchRow(label.Value, false),
            IIsPatternOperation isPattern => new MatchRow(isPattern.Pattern, false),
            _ => new MatchRow(null, false),
        };

    /// <summary>行が合わせて全ての値を覆うかの判定</summary>
    /// <param name="rows">照合の行</param>
    /// <param name="values">照合する値の種類</param>
    /// <param name="compilation">型の変換を調べる compilation</param>
    /// <returns>when の無い行が全ての種類の全ての値に当たるなら true
    /// 合わせて覆いうるだけなら false</returns>
    internal static bool Cover(
        ImmutableArray<MatchRow> rows,
        ImmutableArray<ValueKind> values,
        Compilation compilation
    ) =>
        values.All(value =>
            rows.Any(row => !row.Guarded && row.Fit(value, compilation) == PatternFit.Always)
        );

    /// <summary>Value を union に代えた照合の全ての行に当たる値が残るかの判定</summary>
    /// <param name="rows">Value への照合の行</param>
    /// <param name="values">照合する値の種類</param>
    /// <param name="unions">照合の対象が組なら Value の要素の位置とその値の種類
    /// 組でなければ空</param>
    /// <param name="compilation">型の変換を調べる compilation</param>
    /// <returns>全ての行が前の行の覆わない値に当たるなら true
    /// 前の行が覆いうる値だけに当たる行があれば false</returns>
    /// <remarks>case 型の値だけに当たる行の Value への照合と同じ到達の判定</remarks>
    internal static bool AllReachable(
        ImmutableArray<MatchRow> rows,
        ImmutableArray<ValueKind> values,
        ImmutableArray<(int Position, ImmutableArray<ValueKind> Values)> unions,
        Compilation compilation
    )
    {
        var covered = new PatternFit[values.Length];
        foreach (var row in rows)
        {
            var reached =
                row.Matcher is IPatternOperation pattern
                && WithinCases(pattern, values, unions, compilation);
            for (var index = 0; index < values.Length; index++)
            {
                var fit = row.Fit(values[index], compilation);
                reached |=
                    fit == PatternFit.Always
                        ? covered[index] < PatternFit.Joint
                        : fit != PatternFit.Never && covered[index] == PatternFit.Never;
                if (!row.Guarded)
                    covered[index] = PatternFits.Either(covered[index], fit);
            }

            if (!reached)
                return false;
        }

        return true;
    }

    /// <summary>pattern が union の case 型の値だけに当たるかの判定</summary>
    /// <param name="pattern">照合の対象に当てた pattern</param>
    /// <param name="values">照合する値の種類</param>
    /// <param name="unions">照合の対象が組なら Value の要素の位置とその値の種類
    /// 組でなければ空</param>
    /// <param name="compilation">型の変換を調べる compilation</param>
    /// <returns>絞った型がどれかの case 型か null の定数なら true
    /// 組なら全ての Value の要素の pattern がそうなら true</returns>
    private static bool WithinCases(
        IPatternOperation pattern,
        ImmutableArray<ValueKind> values,
        ImmutableArray<(int Position, ImmutableArray<ValueKind> Values)> unions,
        Compilation compilation
    ) =>
        pattern switch
        {
            IBinaryPatternOperation { OperatorKind: BinaryOperatorKind.Or } either => WithinCases(
                either.LeftPattern,
                values,
                unions,
                compilation
            ) && WithinCases(either.RightPattern, values, unions, compilation),
            IBinaryPatternOperation both => WithinCases(
                both.LeftPattern,
                values,
                unions,
                compilation
            ) || WithinCases(both.RightPattern, values, unions, compilation),
            IRecursivePatternOperation tuple when !unions.IsEmpty => unions.All(union =>
                union.Position < tuple.DeconstructionSubpatterns.Length
                && WithinCases(
                    tuple.DeconstructionSubpatterns[union.Position],
                    union.Values,
                    [],
                    compilation
                )
            ),
            IConstantPatternOperation { Value.ConstantValue: { HasValue: true, Value: null } } =>
                true,
            _ => values.Any(value =>
                value.Type is { } type
                && compilation.ClassifyCommonConversion(pattern.NarrowedType, type)
                    is { IsImplicit: true, IsUserDefined: false, IsNumeric: false }
            ),
        };
}
