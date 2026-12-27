using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Analyzers.Exhaustiveness;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>C# 15 の union の照合に書き換えられる union の Value への照合の報告</summary>
/// <remarks>
/// union の値への型を確かめる pattern を Value に当てる C# 15 での <c>pet.Value switch</c> の <c>pet switch</c> への書き換え(TYPMOD302)
/// 外側の case を束縛して内側の union を照合する層の一つの入れ子の pattern への書き換え(TYPMOD306)
/// 報告の条件: 書き換えた照合を同じ位置に置いた compiler の判定でのエラーの無さ
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnionMatchingMigrationAnalyzer : DiagnosticAnalyzer
{
    /// <summary>union の照合に書き換えられる Value への照合の診断</summary>
    private static readonly DiagnosticDescriptor MatchingRule = new(
        id: "TYPMOD302",
        title: "C# 15 の union の照合に書き換えられる Value への照合",
        messageFormat: "union '{0}' の Value への照合は、C# 15 の union への照合に書き換えられる。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true
    );

    /// <summary>一つの入れ子の pattern に書き換えられる層の診断</summary>
    private static readonly DiagnosticDescriptor NestedRule = new(
        id: "TYPMOD306",
        title: "C# 15 の一つの pattern に書き換えられる入れ子の union への照合",
        messageFormat: "union '{0}' の case の中の union への照合は、C# 15 の一つの入れ子の pattern に書き換えられる。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true
    );

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [MatchingRule, NestedRule];

    /// <summary>照合の構文の解析の登録</summary>
    /// <param name="context">解析登録 context</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var compilation = new ProbeCompilation(start.Compilation);
            start.RegisterSyntaxNodeAction(
                node => Analyze(node, compilation),
                SyntaxKind.SwitchExpression,
                SyntaxKind.SwitchStatement,
                SyntaxKind.IsPatternExpression,
                SyntaxKind.IsExpression
            );
        });
    }

    /// <summary>C# 15 の版の union の Value への照合と層の報告</summary>
    /// <param name="context">構文の解析 context</param>
    /// <param name="compilation">試験の tree に差し替える元の compilation</param>
    private static void Analyze(SyntaxNodeAnalysisContext context, ProbeCompilation compilation)
    {
        if (!CSharp15.HasUnions(context.Node.SyntaxTree))
            return;

        if (
            UnionValueMatching.Of(context.Node, context.SemanticModel, context.CancellationToken)
                is { } match
            && !new RewriteProbe(
                compilation,
                context.Node,
                UnionMatchRewrite.Of(
                    context.Node,
                    match,
                    context.SemanticModel,
                    context.CancellationToken
                ),
                context.CancellationToken
            ).HasErrors
        )
            context.ReportDiagnostic(
                Diagnostic.Create(MatchingRule, match.Access.GetLocation(), match.Union.Name)
            );

        if (
            LayeredUnionMatching.Of(
                context.Node,
                compilation,
                context.SemanticModel,
                context.CancellationToken
            ) is
            { Subject: var outer }
        )
            context.ReportDiagnostic(
                Diagnostic.Create(NestedRule, outer.Access.GetLocation(), outer.Union.Name)
            );
    }
}
