using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace TypeModeling.Analyzers.Exhaustiveness;

/// <summary>switch 式と switch 文ごとに足す、存在しない値を覆う pattern の計画</summary>
internal static class ExhaustivenessPlans
{
    /// <summary>覆う pattern を持つか、union 型を照合する switch だけの計画</summary>
    /// <typeparam name="TSwitch">switch 式か switch 文の構文</typeparam>
    /// <param name="switches">計画を立てる switch</param>
    /// <param name="model">switch を含む tree の semantic model</param>
    /// <param name="cancellationToken">解析の cancellation token</param>
    /// <returns>switch から足す pattern への対応</returns>
    /// <remarks>
    /// C# は switch 文の網羅を判定しないので、union 型を照合する文は足す pattern が無くても試験で case の欠けを判定する
    /// 入れ子が NestingLimit.Depth を超える switch は計画を持たず網羅の抑止と診断の対象外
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
            if (
                PositionCollector.Collect(model.GetOperation(node, cancellationToken)) is not { } positions
                || FillerPatterns.For(positions, new TypeText(model, node.SpanStart), model.Compilation, opened: false) is not { } plan
            )
                continue;

            if (!plan.Leading.IsEmpty || !plan.Trailing.IsEmpty || positions.Any(position => position.Union is not null))
                plans.Add(node, plan);
        }

        return plans.ToImmutable();
    }

    /// <summary>外の assembly で NonExhaustive を付けた型を照合する switch だけの、その型を開いた計画</summary>
    /// <typeparam name="TSwitch">switch 式か switch 文の構文</typeparam>
    /// <param name="switches">計画を立てる switch</param>
    /// <param name="model">switch を含む tree の semantic model</param>
    /// <param name="cancellationToken">解析の cancellation token</param>
    /// <returns>switch から、開いた計画と外の非網羅の型の名前への対応</returns>
    /// <remarks>開いた型の位置では、enum の名前の無い値を覆う pattern を省き、case を挙げる部分 pattern を null にだけ当たるものにする</remarks>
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
                || FillerPatterns.For(positions, new TypeText(model, node.SpanStart), model.Compilation, opened: true) is not { } fillers
            )
                continue;

            plans.Add(node, new OpenedPlan(fillers with { Opened = nodes }, string.Join(", ", types)));
        }

        return plans.ToImmutable();
    }
}
