using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Exhaustiveness;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.ExplicitCase;

/// <summary>閉じた型への switch が後から足す case を受け取る arm を持つことの検出</summary>
/// <remarks>
/// 既定で無効
/// 利用者の診断の設定で有効にしたときだけの C# が許す catch-all の arm の拒否
/// 対象: 閉じた class・閉じた enum・union 型の Value への switch 式と switch 文
/// 拒否しない arm: switch 式で compiler が網羅に数えない when 付きの arm
/// 理由: 足した case の欠落の compiler による報せ
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ExplicitCaseAnalyzer : DiagnosticAnalyzer
{
    /// <summary>後から足す case を受け取る arm の診断</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD021",
        title: "閉じた型の case を挙げない arm",
        messageFormat: "この pattern は、'{0}' に後から足す case を受け取るか、受け取らないと確かめられない。case を一つずつ挙げ、not や list pattern の内側に置かない。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: false
    );

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>operation 解析の登録</summary>
    /// <param name="context">解析登録 context</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterOperationAction(AnalyzeSwitchExpression, OperationKind.SwitchExpression);
        context.RegisterOperationAction(AnalyzeSwitch, OperationKind.Switch);
    }

    /// <summary>switch 式の arm の報告</summary>
    /// <param name="context">operation 解析 context</param>
    private static void AnalyzeSwitchExpression(OperationAnalysisContext context)
    {
        var switchExpression = (ISwitchExpressionOperation)context.Operation;
        Report(
            context,
            switchExpression.Value,
            [.. switchExpression.Arms.Select(arm => new MatchArm(arm.Pattern, arm.Pattern.Syntax))]
        );
    }

    /// <summary>switch 文の case と default の label の報告</summary>
    /// <param name="context">operation 解析 context</param>
    private static void AnalyzeSwitch(OperationAnalysisContext context)
    {
        var switchStatement = (ISwitchOperation)context.Operation;
        Report(
            context,
            switchStatement.Value,
            [
                .. switchStatement
                    .Cases.SelectMany(section => section.Clauses)
                    .Select(StatementArm)
                    .OfType<MatchArm>(),
            ]
        );
    }

    /// <summary>探索で見つけた arm の報告</summary>
    /// <param name="context">operation 解析 context</param>
    /// <param name="value">switch の入力の式</param>
    /// <param name="arms">switch の全ての arm</param>
    private static void Report(
        OperationAnalysisContext context,
        IOperation value,
        ImmutableArray<MatchArm> arms
    )
    {
        var conversions = new TypeConversions(context.Compilation);
        foreach (
            var catchAll in CatchAllArms.Find(
                value,
                arms,
                conversions,
                context.Compilation.Assembly
            )
        )
            context.ReportDiagnostic(
                Diagnostic.Create(Rule, catchAll.Node.GetLocation(), catchAll.Family)
            );
    }

    /// <summary>switch 文の case の label</summary>
    /// <param name="clause">case の label の operation</param>
    /// <returns>pattern の label と default の label
    /// case を挙げるだけの定数の label なら null</returns>
    /// <remarks>compiler が case の欠落を報せない switch 文での when があっても数える arm</remarks>
    private static MatchArm? StatementArm(ICaseClauseOperation clause) =>
        clause switch
        {
            IPatternCaseClauseOperation pattern => new MatchArm(
                pattern.Pattern,
                pattern.Pattern.Syntax
            ),
            IDefaultCaseClauseOperation => new MatchArm(null, clause.Syntax),
            _ => null,
        };
}
