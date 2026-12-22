using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace TypeModeling.Analyzers.Exhaustiveness;

/// <summary>switch 式と switch 文ごとに足す、存在しない値を覆う pattern の計画</summary>
internal static class ExhaustivenessPlans
{
    /// <summary>覆う pattern を持つ switch だけの計画</summary>
    /// <typeparam name="TSwitch">switch 式か switch 文の構文</typeparam>
    /// <param name="switches">計画を立てる switch</param>
    /// <param name="model">switch を含む tree の semantic model</param>
    /// <param name="cancellationToken">解析の cancellation token</param>
    /// <returns>switch から足す pattern への対応</returns>
    internal static ImmutableDictionary<TSwitch, ImmutableArray<string>> For<TSwitch>(
        IEnumerable<TSwitch> switches,
        SemanticModel model,
        CancellationToken cancellationToken
    )
        where TSwitch : SyntaxNode
    {
        var plans = ImmutableDictionary.CreateBuilder<TSwitch, ImmutableArray<string>>();
        foreach (var node in switches.Distinct())
        {
            var positions = PositionCollector.Collect(model.GetOperation(node, cancellationToken));
            var fillers = FillerPatterns.For(positions, new TypeText(model, node.SpanStart), model.Compilation);
            if (!fillers.IsEmpty)
                plans.Add(node, fillers);
        }

        return plans.ToImmutable();
    }
}
