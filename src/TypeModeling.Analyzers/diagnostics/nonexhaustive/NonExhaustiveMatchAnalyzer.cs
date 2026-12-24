using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Analyzers.Exhaustiveness;

namespace TypeModeling.Analyzers.Diagnostics.NonExhaustive;

/// <summary>外の assembly で NonExhaustive を付けた型の残りの arm の無い照合の検出</summary>
/// <remarks>
/// Rust の non_exhaustive の enum を crate の外で照合するときの wildcard の arm の要求に当たる検査
/// 知っている case を全て扱う switch の後から足す case を表すよう開いた試験での compiler の再判定
/// 値が残るときの報告
/// 全ての case を挙げた default の無い switch 文も網羅の意図とする見なし
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NonExhaustiveMatchAnalyzer : DiagnosticAnalyzer
{
    /// <summary>外の非網羅の型の照合が残りの arm を持たないことの診断</summary>
    internal static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD034",
        title: "外の assembly で NonExhaustive を付けた型の、残りの arm の無い照合",
        messageFormat: "{0} は定義した assembly の外では後から case を足せるので、知っている case を全て扱っても照合に残りの arm が要る。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Error,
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

    /// <summary>tree の switch 式と default の無い switch 文の報告</summary>
    /// <param name="context">semantic model 解析 context</param>
    /// <param name="probeCompilation">試験の tree に差し替える元の compilation</param>
    private static void Analyze(
        SemanticModelAnalysisContext context,
        ProbeCompilation probeCompilation
    )
    {
        var model = context.SemanticModel;
        var nodes = model.SyntaxTree.GetRoot(context.CancellationToken).DescendantNodes().ToArray();
        var switchExpressions = Report(
            nodes.OfType<SwitchExpressionSyntax>(),
            model,
            (plans, token) =>
                ExhaustivenessProbe.Run(probeCompilation, model.SyntaxTree, plans, token),
            context.CancellationToken
        );
        var statements = Report(
            nodes
                .OfType<SwitchStatementSyntax>()
                .Where(statement =>
                    !statement
                        .Sections.SelectMany(section => section.Labels)
                        .Any(label => label is DefaultSwitchLabelSyntax)
                ),
            model,
            (plans, token) => StatementProbe.Run(probeCompilation, model.SyntaxTree, plans, token),
            context.CancellationToken
        );
        foreach (var (location, types) in switchExpressions.Concat(statements))
            context.ReportDiagnostic(Diagnostic.Create(Rule, location, types));
    }

    /// <summary>知っている case を全て扱い開いた試験で値を残す switch</summary>
    /// <typeparam name="TSwitch">switch 式か switch 文の構文</typeparam>
    /// <param name="switches">判定する switch</param>
    /// <param name="model">switch を含む tree の semantic model</param>
    /// <param name="run">計画から試験の結果を得る試験</param>
    /// <param name="cancellationToken">解析の cancellation token</param>
    /// <returns>報告する switch keyword の位置と開いた型の名前</returns>
    private static (Location Location, string Types)[] Report<TSwitch>(
        IEnumerable<TSwitch> switches,
        SemanticModel model,
        System.Func<
            IReadOnlyDictionary<TSwitch, FillerPlan>,
            CancellationToken,
            ImmutableDictionary<TSwitch, ProbeOutcome>
        > run,
        CancellationToken cancellationToken
    )
        where TSwitch : SyntaxNode
    {
        var opened = ExhaustivenessPlans.Opened(switches, model, cancellationToken);
        if (opened.IsEmpty)
            return [];

        var closedPlans = ExhaustivenessPlans.For(opened.Keys, model, cancellationToken);
        var closed = run(
            opened.Keys.ToDictionary(
                node => node,
                node => closedPlans.TryGetValue(node, out var plan) ? plan : FillerPlan.None
            ),
            cancellationToken
        );
        var open = run(
            opened.ToDictionary(pair => pair.Key, pair => pair.Value.Fillers),
            cancellationToken
        );
        return opened
            .Where(pair => closed[pair.Key].IsExhaustive && open[pair.Key].MissesValues)
            .Select(pair => (Keyword(pair.Key).GetLocation(), pair.Value.Types))
            .ToArray();
    }

    /// <summary>switch の keyword</summary>
    /// <param name="node">switch 式か switch 文</param>
    /// <returns>switch keyword</returns>
    private static SyntaxToken Keyword(SyntaxNode node) =>
        node is SwitchExpressionSyntax switchExpression
            ? switchExpression.SwitchKeyword
            : ((SwitchStatementSyntax)node).SwitchKeyword;
}
