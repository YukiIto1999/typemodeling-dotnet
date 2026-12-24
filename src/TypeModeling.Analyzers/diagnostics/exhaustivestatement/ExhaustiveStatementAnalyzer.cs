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
/// C# が判定しない switch 文の網羅の case のラベルを arm に写した switch 式による判定
/// default 節の無い文と default 節が throw だけの文を網羅の意図とみなした扱わない値の報告
/// throw でない default 節を一部の case だけを扱う意図とみなした報告の省略
/// switch 式の arm と同じ規則による到達できないラベルの報告
/// 入れ子か部分 pattern の数の上限を超えて判定できない閉じた型の値の文の扱わない値を残す扱い
/// 理由: 既定で error の網羅の判定の未判定での素通りの防止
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
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>default 節の無い switch 文が閉じた型の case を残すことの診断</summary>
    private static readonly DiagnosticDescriptor NotExhaustiveRule = new(
        id: "TYPMOD033",
        title: "default 節の無い閉じた型の値の switch 文で、扱わない case を残すこと",
        messageFormat: "閉じた型の値の switch 文が扱わない case を残す。全ての case の節を足すか、一部の case だけを扱う意図なら default 節を書く。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [MissesCaseRule, NotExhaustiveRule, UnreachableArmAnalyzer.Rule];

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

    /// <summary>tree の switch 文の扱わない値と到達できないラベルの報告</summary>
    /// <param name="context">semantic model 解析 context</param>
    /// <param name="probeCompilation">試験の tree に差し替える元の compilation</param>
    private static void Analyze(
        SemanticModelAnalysisContext context,
        ProbeCompilation probeCompilation
    )
    {
        var model = context.SemanticModel;
        var statements = model
            .SyntaxTree.GetRoot(context.CancellationToken)
            .DescendantNodes()
            .OfType<SwitchStatementSyntax>()
            .ToArray();
        var plans = ExhaustivenessPlans.For(statements, model, context.CancellationToken);
        ReportUnplanned(context, statements, plans);
        var outcomes = StatementProbe.Run(
            probeCompilation,
            model.SyntaxTree,
            plans,
            context.CancellationToken
        );
        var opened = StatementProbe.Run(
            probeCompilation,
            model.SyntaxTree,
            ExhaustivenessPlans
                .Opened(outcomes.Keys, model, context.CancellationToken)
                .ToDictionary(pair => pair.Key, pair => pair.Value.Fillers),
            context.CancellationToken
        );
        foreach (var (statement, outcome) in outcomes.Select(pair => (pair.Key, pair.Value)))
        {
            if (
                outcome.MissesValues
                && MissedCaseRule(statement, model, context.CancellationToken) is { } rule
            )
                context.ReportDiagnostic(
                    Diagnostic.Create(rule, statement.SwitchKeyword.GetLocation())
                );

            ReportUnreachableLabels(
                context,
                statement,
                outcome,
                opened.TryGetValue(statement, out var openedOutcome) ? openedOutcome : null
            );
        }
    }

    /// <summary>試験の計画の無い閉じた型の値の switch 文の扱わない値の報告</summary>
    /// <param name="context">semantic model 解析 context</param>
    /// <param name="statements">tree の全ての switch 文</param>
    /// <param name="plans">試験の計画を持つ switch 文</param>
    /// <remarks>入れ子か部分 pattern の数の上限を超えて判定できない文の扱わない値を残す扱い</remarks>
    private static void ReportUnplanned(
        SemanticModelAnalysisContext context,
        SwitchStatementSyntax[] statements,
        ImmutableDictionary<SwitchStatementSyntax, FillerPlan> plans
    )
    {
        var model = context.SemanticModel;
        foreach (var statement in statements)
        {
            if (
                !plans.ContainsKey(statement)
                && PositionCollector.IsClosedStatement(
                    model.GetOperation(statement, context.CancellationToken)
                )
                && MissedCaseRule(statement, model, context.CancellationToken) is { } rule
            )
                context.ReportDiagnostic(
                    Diagnostic.Create(rule, statement.SwitchKeyword.GetLocation())
                );
        }
    }

    /// <summary>switch 文の到達できないラベルの報告</summary>
    /// <param name="context">semantic model 解析 context</param>
    /// <param name="statement">試験した switch 文</param>
    /// <param name="outcome">閉じた型の試験の結果</param>
    /// <param name="openedOutcome">閉じた型を開いた試験の結果か試験しなかった文の null</param>
    private static void ReportUnreachableLabels(
        SemanticModelAnalysisContext context,
        SwitchStatementSyntax statement,
        ProbeOutcome outcome,
        ProbeOutcome? openedOutcome
    )
    {
        var labels = StatementProbe.Labels(statement).ToArray();
        for (var index = 0; index < labels.Length; index++)
        {
            if (
                outcome.IsUnreachable(index)
                && (openedOutcome is null || openedOutcome.IsUnreachable(index))
                && !IsUnreachableWithoutClosedTypes(
                    context.SemanticModel,
                    labels[index],
                    context.CancellationToken
                )
            )
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        UnreachableArmAnalyzer.Rule,
                        StatementProbe.Matcher(labels[index]).GetLocation()
                    )
                );
        }
    }

    /// <summary>値を残す switch 文に当てる診断</summary>
    /// <param name="statement">case のラベルが値を残す switch 文</param>
    /// <param name="model">元の semantic model</param>
    /// <param name="cancellationToken">解析の cancellation token</param>
    /// <returns>default 節が throw だけなら TYPMOD025
    /// default 節が無く入力が閉じた型か union の値なら TYPMOD033
    /// それ以外は null</returns>
    private static DiagnosticDescriptor? MissedCaseRule(
        SwitchStatementSyntax statement,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        var fallback = statement.Sections.FirstOrDefault(section =>
            section.Labels.Any(label => label is DefaultSwitchLabelSyntax)
        );
        if (fallback is not null)
            return fallback.Statements is { Count: 1 } statements && IsSingleThrow(statements[0])
                ? MissesCaseRule
                : null;

        return PositionCollector.IsClosedStatement(model.GetOperation(statement, cancellationToken))
            ? NotExhaustiveRule
            : null;
    }

    /// <summary>throw の文一つかの判定</summary>
    /// <param name="statement">default の節の唯一の文</param>
    /// <returns>throw の文か throw の文一つだけの block なら true</returns>
    private static bool IsSingleThrow(StatementSyntax statement) =>
        statement switch
        {
            ThrowStatementSyntax => true,
            BlockSyntax { Statements.Count: 1 } block => block.Statements[0]
                is ThrowStatementSyntax,
            _ => false,
        };

    /// <summary>閉じた型を考えなくても compiler が到達できないと判定するラベルかの判定</summary>
    /// <param name="model">元の semantic model</param>
    /// <param name="label">判定するラベル</param>
    /// <param name="cancellationToken">解析の cancellation token</param>
    /// <returns>compiler が既に CS8120 を出している場合に true</returns>
    private static bool IsUnreachableWithoutClosedTypes(
        SemanticModel model,
        SwitchLabelSyntax label,
        CancellationToken cancellationToken
    ) =>
        model
            .GetDiagnostics(label.Span, cancellationToken)
            .Any(diagnostic => diagnostic.Id == CompilerUnreachableCaseId);
}
