using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Analyzers.Exhaustiveness;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.UnionNull;

/// <summary>null を取りうる case 型を持つ union の Value の照合での null を扱わない switch 式の検出</summary>
/// <remarks>
/// C# 15 が union の照合に出す CS8655 と同じ判定
/// object の Value の型による compiler の CS8509 と網羅の抑止によるその消去
/// 抑止の後にも null の扱いの抜けを残すための判定
/// 判定の方法: 存在しない値を覆う arm を足した試験の switch 式への compiler の CS8655 の有無
/// switch の入力そのものと組の式の要素にある Value の網羅の判定と同じ位置ごとの null の扱いの判定
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnionNullAnalyzer : DiagnosticAnalyzer
{
    /// <summary>扱わない null の値に当たる入力全体への pattern を持つ診断の property の名前</summary>
    public const string NullPatternProperty = "NullPattern";

    /// <summary>null を扱わない union の Value の照合の診断</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD028",
        title: "null を取りうる case 型を持つ union の照合で null を扱わないこと",
        messageFormat: "union '{0}' は null を取りうる case 型を持つので、Value の照合は null を扱う。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>tree ごとの解析の登録</summary>
    /// <param name="context">解析登録 context</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var probeCompilation = new ProbeCompilation(start.Compilation);
            start.RegisterSemanticModelAction(model => Analyze(model, probeCompilation));
        });
    }

    /// <summary>tree の null を扱わない union の Value の switch 式の報告</summary>
    /// <param name="context">semantic model 解析 context</param>
    /// <param name="probeCompilation">試験の tree に差し替える元の compilation</param>
    /// <remarks>
    /// 足す arm だけの試験で null の他の値を扱い null だけを残した switch 式の選択
    /// 残した null の位置の Value の位置ごとの決定
    /// 決め方: その位置が null でない値を全て扱う arm を後に足した試験での CS8655 の残り
    /// </remarks>
    private static void Analyze(
        SemanticModelAnalysisContext context,
        ProbeCompilation probeCompilation
    )
    {
        var model = context.SemanticModel;
        var targets = Targets(model, context.CancellationToken);
        if (targets.IsEmpty)
            return;

        var outcomes = ExhaustivenessProbe.Run(
            probeCompilation,
            model.SyntaxTree,
            targets.ToImmutableDictionary(target => target.Key, target => target.Value.Plan),
            context.CancellationToken
        );
        var pending = outcomes
            .Where(outcome => outcome.Value.LeavesNull)
            .ToDictionary(outcome => outcome.Key, _ => 0);
        while (pending.Count > 0)
        {
            var probes = ExhaustivenessProbe.Run(
                probeCompilation,
                model.SyntaxTree,
                pending.ToImmutableDictionary(
                    entry => entry.Key,
                    entry => targets[entry.Key].Isolating(entry.Value)
                ),
                context.CancellationToken
            );
            var next = new Dictionary<SwitchExpressionSyntax, int>();
            foreach (
                var (switchExpression, index) in pending.Select(entry => (entry.Key, entry.Value))
            )
            {
                var position = targets[switchExpression].Positions[index];
                if (probes[switchExpression].LeavesNull)
                    context.ReportDiagnostic(
                        Diagnostic.Create(
                            Rule,
                            switchExpression.SwitchKeyword.GetLocation(),
                            ImmutableDictionary<string, string?>.Empty.Add(
                                NullPatternProperty,
                                position.Path.Wrap("null")
                            ),
                            position.Union!.Name
                        )
                    );
                else if (index + 1 < targets[switchExpression].Positions.Length)
                    next.Add(switchExpression, index + 1);
            }

            pending = next;
        }
    }

    /// <summary>null を取りうる case 型を持つ union の Value を照合する switch 式</summary>
    /// <param name="model">tree の semantic model</param>
    /// <param name="cancellationToken">解析の cancellation token</param>
    /// <returns>switch 式ごとの足す arm と Value の位置
    /// 入れ子が上限を超える switch 式は含めない対象</returns>
    private static ImmutableDictionary<SwitchExpressionSyntax, Target> Targets(
        SemanticModel model,
        System.Threading.CancellationToken cancellationToken
    )
    {
        var targets = ImmutableDictionary.CreateBuilder<SwitchExpressionSyntax, Target>();
        foreach (
            var node in model
                .SyntaxTree.GetRoot(cancellationToken)
                .DescendantNodes()
                .OfType<SwitchExpressionSyntax>()
        )
        {
            if (
                PositionCollector.Collect(model.GetOperation(node, cancellationToken))
                is not { } positions
            )
                continue;

            ImmutableArray<PatternPosition> values =
            [
                .. positions.Where(position =>
                    position is { Union: { } union, MatchesUnion: false }
                    && UnionTypeSet.HasNullableCase(union)
                ),
            ];
            if (
                values.IsEmpty
                || FillerPatterns.For(
                    positions,
                    new TypeText(model, node.SpanStart),
                    model.Compilation,
                    opened: false
                )
                    is not { } plan
            )
                continue;

            targets.Add(node, new Target(plan, values));
        }

        return targets.ToImmutable();
    }

    /// <summary>試験する switch 式の足す arm と Value の位置</summary>
    /// <param name="Plan">存在しない値を覆う arm の pattern</param>
    /// <param name="Positions">null を取りうる case 型を持つ union の Value の位置</param>
    private sealed record Target(FillerPlan Plan, ImmutableArray<PatternPosition> Positions)
    {
        /// <summary>一つの Value の位置が null の値だけを残す arm の pattern</summary>
        /// <param name="index">調べる Value の位置の番号</param>
        /// <returns>その位置が null でない値を全て扱う arm を元の arm の後に足した pattern</returns>
        /// <remarks>元の arm の到達の判定を変えない元の arm の後の配置
        /// 残る値: その位置が null の値だけ</remarks>
        internal FillerPlan Isolating(int index) =>
            Plan with
            {
                Trailing = Plan.Trailing.Add(Positions[index].Path.Wrap("not null")),
            };
    }
}
