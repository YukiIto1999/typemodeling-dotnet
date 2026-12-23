using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Analyzers.Diagnostics.UnreachableArm;
using TypeModeling.Analyzers.Exhaustiveness;

namespace TypeModeling.Analyzers.Diagnostics.ExhaustiveStatement;

/// <summary>閉じた型を判別する switch 文の網羅と到達の判定</summary>
/// <remarks>
/// C# は switch 文の網羅を判定しないので、case のラベルを arm に写した switch 式の判定を使う。
/// default 節が throw だけの文を網羅の意図とみなして扱わない値を報告し、到達できないラベルは switch 式の arm と同じ規則で報告する
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ExhaustiveStatementAnalyzer : DiagnosticAnalyzer
{
    /// <summary>compiler 自身が出す到達できない case のラベルの診断の ID</summary>
    private const string CompilerUnreachableCaseId = "CS8120";

    /// <summary>default 節が throw だけの switch 文が閉じた型の値を残すことの診断</summary>
    private static readonly DiagnosticDescriptor MissesCaseRule = new(
        id: "TYPMOD025",
        title: "default 節が throw だけの switch 文で、閉じた型の扱わない値を残すこと",
        messageFormat: "default 節が throw だけの switch 文は全ての case を扱う意図だが、閉じた型の扱わない値が残る。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [MissesCaseRule, UnreachableArmAnalyzer.Rule];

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

    /// <summary>tree の switch 文の、扱わない値と到達できないラベルの報告</summary>
    /// <param name="context">semantic model 解析 context</param>
    /// <param name="probeCompilation">試験の tree に差し替える元の compilation</param>
    private static void Analyze(SemanticModelAnalysisContext context, ProbeCompilation probeCompilation)
    {
        var model = context.SemanticModel;
        var statements = model.SyntaxTree.GetRoot(context.CancellationToken)
            .DescendantNodes()
            .OfType<SwitchStatementSyntax>();
        var plans = ExhaustivenessPlans.For(statements, model, context.CancellationToken);
        var outcomes = StatementProbe.Run(probeCompilation, model.SyntaxTree, plans, context.CancellationToken);
        var opened = StatementProbe.Run(
            probeCompilation,
            model.SyntaxTree,
            ExhaustivenessPlans.Opened(outcomes.Keys, model, context.CancellationToken).ToDictionary(pair => pair.Key, pair => pair.Value.Fillers),
            context.CancellationToken);
        foreach (var (statement, outcome) in outcomes.Select(pair => (pair.Key, pair.Value)))
        {
            if (outcome.MissesValues && HasThrowingDefault(statement))
                context.ReportDiagnostic(Diagnostic.Create(MissesCaseRule, statement.SwitchKeyword.GetLocation()));

            var labels = StatementProbe.Labels(statement).ToArray();
            for (var index = 0; index < labels.Length; index++)
            {
                if (outcome.IsUnreachable(index) &&
                    (!opened.TryGetValue(statement, out var openedOutcome) || openedOutcome.IsUnreachable(index)) &&
                    !IsUnreachableWithoutClosedTypes(model, labels[index], context.CancellationToken))
                    context.ReportDiagnostic(Diagnostic.Create(UnreachableArmAnalyzer.Rule, StatementProbe.Matcher(labels[index]).GetLocation()));
            }
        }
    }

    /// <summary>default 節が throw だけの switch 文かの判定</summary>
    /// <param name="statement">switch 文</param>
    /// <returns>default のラベルの節の文が throw の文一つか、throw の文一つだけの block なら true</returns>
    private static bool HasThrowingDefault(SwitchStatementSyntax statement) =>
        statement.Sections
            .FirstOrDefault(section => section.Labels.Any(label => label is DefaultSwitchLabelSyntax))
            ?.Statements is { Count: 1 } statements
        && IsSingleThrow(statements[0]);

    /// <summary>throw の文一つかの判定</summary>
    /// <param name="statement">default の節の唯一の文</param>
    /// <returns>throw の文か、throw の文一つだけの block なら true</returns>
    private static bool IsSingleThrow(StatementSyntax statement) =>
        statement switch
        {
            ThrowStatementSyntax => true,
            BlockSyntax { Statements.Count: 1 } block => block.Statements[0] is ThrowStatementSyntax,
            _ => false,
        };

    /// <summary>閉じた型を考えなくても compiler が到達できないと判定するラベルかの判定</summary>
    /// <param name="model">元の semantic model</param>
    /// <param name="label">判定するラベル</param>
    /// <param name="cancellationToken">解析の cancellation token</param>
    /// <returns>compiler が既に CS8120 を出している場合に true</returns>
    private static bool IsUnreachableWithoutClosedTypes(SemanticModel model, SwitchLabelSyntax label, CancellationToken cancellationToken) =>
        model.GetDiagnostics(label.Span, cancellationToken).Any(diagnostic => diagnostic.Id == CompilerUnreachableCaseId);
}
