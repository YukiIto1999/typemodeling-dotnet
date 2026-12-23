using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace TypeModeling.Analyzers.Exhaustiveness;

/// <summary>switch 式と switch 文ごとに足す pattern の計画
/// 存在しない値を覆う pattern</summary>
internal static class ExhaustivenessPlans
{
    /// <summary>覆う pattern を持つか union 型を照合する switch と閉じた型の値の switch 文だけの計画</summary>
    /// <typeparam name="TSwitch">switch 式か switch 文の構文</typeparam>
    /// <param name="switches">計画を立てる switch</param>
    /// <param name="model">switch を含む tree の semantic model</param>
    /// <param name="cancellationToken">解析の cancellation token</param>
    /// <returns>switch から足す pattern への対応</returns>
    /// <remarks>
    /// union 型を照合する文と閉じた型の値の文での足す pattern の無い試験での case の欠けの判定
    /// 理由: C# の switch 文の網羅の判定の欠如
    /// 名指せない派生を持つ閉じた class の値の文の足す pattern の無い計画の保持
    /// 理由: 名指せない派生の扱わない case としての数え
    /// 入れ子が NestingLimit.Depth を超えるか部分 pattern の数が PatternBudget.Elements を超える switch の計画の欠如
    /// 計画の無い switch 式の網羅の非抑止と計画の無い閉じた型の値の文の呼び出し側での扱わない値を残す扱い
    /// </remarks>
    internal static ImmutableDictionary<TSwitch, FillerPlan> For<TSwitch>(
        IEnumerable<TSwitch> switches,
        SemanticModel model,
        CancellationToken cancellationToken
    )
        where TSwitch : SyntaxNode
    {
        var plans = ImmutableDictionary.CreateBuilder<TSwitch, FillerPlan>();
        foreach (var node in switches.Distinct())
        {
            var operation = model.GetOperation(node, cancellationToken);
            if (
                PositionCollector.Collect(operation) is not { } positions
                || FillerPatterns.For(
                    positions,
                    new TypeText(model, node.SpanStart),
                    model.Compilation,
                    opened: false
                )
                    is not { } plan
            )
                continue;

            if (
                !plan.Leading.IsEmpty
                || !plan.Trailing.IsEmpty
                || positions.Any(position => position.Union is not null)
                || PositionCollector.IsClosedStatement(operation)
            )
                plans.Add(node, plan);
        }

        return plans.ToImmutable();
    }

    /// <summary>外の assembly で NonExhaustive を付けた型を照合する switch だけの計画
    /// その型を開いた計画</summary>
    /// <typeparam name="TSwitch">switch 式か switch 文の構文</typeparam>
    /// <param name="switches">計画を立てる switch</param>
    /// <param name="model">switch を含む tree の semantic model</param>
    /// <param name="cancellationToken">解析の cancellation token</param>
    /// <returns>switch から開いた計画と外の非網羅の型の名前への対応</returns>
    /// <remarks>開いた型の位置での enum の名前の無い値を覆う pattern の省略
    /// 開いた型の位置での case を挙げる部分 pattern の null にだけ当たるものへの置き換え</remarks>
    internal static ImmutableDictionary<TSwitch, OpenedPlan> Opened<TSwitch>(
        IEnumerable<TSwitch> switches,
        SemanticModel model,
        CancellationToken cancellationToken
    )
        where TSwitch : SyntaxNode
    {
        var plans = ImmutableDictionary.CreateBuilder<TSwitch, OpenedPlan>();
        foreach (var node in switches.Distinct())
        {
            var operation = model.GetOperation(node, cancellationToken);
            var (nodes, types) = OpenedCases.Find(operation, model.Compilation.Assembly);
            if (
                types.IsEmpty
                || PositionCollector.Collect(operation) is not { } positions
                || FillerPatterns.For(
                    positions,
                    new TypeText(model, node.SpanStart),
                    model.Compilation,
                    opened: true
                )
                    is not { } fillers
            )
                continue;

            plans.Add(
                node,
                new OpenedPlan(fillers with { Opened = nodes }, string.Join(", ", types))
            );
        }

        return plans.ToImmutable();
    }
}
