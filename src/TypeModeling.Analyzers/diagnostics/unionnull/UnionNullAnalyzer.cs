using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Exhaustiveness;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.UnionNull;

/// <summary>null を取りうる case 型を持つ union の Value の照合で、null を扱わない switch 式の検出</summary>
/// <remarks>
/// C# 15 が union の照合に出す CS8655 と同じ判定。Value の型は object なので、compiler は CS8509 を出し、網羅の抑止がそれを消す。
/// 抑止の後にも null の扱いの抜けを残すため、存在しない値を覆う arm を足した試験の switch 式に compiler が CS8655 を出すかで判定する
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnionNullAnalyzer : DiagnosticAnalyzer
{
    /// <summary>null を扱わない union の Value の照合の診断</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD028",
        title: "null を取りうる case 型を持つ union の照合で null を扱わないこと",
        messageFormat: "union '{0}' は null を取りうる case 型を持つので、Value の照合は null を扱う。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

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

    /// <summary>tree の、null を扱わない union の Value の switch 式の報告</summary>
    /// <param name="context">semantic model 解析 context</param>
    /// <param name="probeCompilation">試験の tree に差し替える元の compilation</param>
    private static void Analyze(SemanticModelAnalysisContext context, ProbeCompilation probeCompilation)
    {
        var model = context.SemanticModel;
        var targets = model.SyntaxTree.GetRoot(context.CancellationToken)
            .DescendantNodes()
            .OfType<SwitchExpressionSyntax>()
            .Select(node => (Switch: node, Union: NullableUnionOf(model.GetOperation(node, context.CancellationToken))))
            .Where(target => target.Union is not null)
            .ToImmutableDictionary(target => target.Switch, target => target.Union!);
        if (targets.IsEmpty)
            return;

        var plans = ExhaustivenessPlans.For(targets.Keys, model, context.CancellationToken);
        var outcomes = ExhaustivenessProbe.Run(probeCompilation, model.SyntaxTree, plans, context.CancellationToken);
        foreach (var (switchExpression, outcome) in outcomes.Select(pair => (pair.Key, pair.Value)))
        {
            if (outcome.LeavesNull)
                context.ReportDiagnostic(Diagnostic.Create(Rule, switchExpression.SwitchKeyword.GetLocation(), targets[switchExpression].Name));
        }
    }

    /// <summary>switch 式が照合する Value の、null を取りうる case 型を持つ union</summary>
    /// <param name="operation">switch 式の operation</param>
    /// <returns>入力が union の Value で、union が null を取りうる case 型を持てばその union。それ以外は null</returns>
    private static INamedTypeSymbol? NullableUnionOf(IOperation? operation) =>
        operation is ISwitchExpressionOperation { Value: var value } &&
        PositionCollector.UnionOfValue(value) is { } union &&
        UnionTypeSet.HasNullableCase(union)
            ? union
            : null;
}
