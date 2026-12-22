using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Analyzers.Facts;
using TypeModeling.Analyzers.Generation.Union;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>廃止を予告中の、partial コンストラクタで case 型を並べる union 宣言の形の報告</summary>
/// <remarks>
/// partial コンストラクタは C# 14 だけで書け、同じ意味の <c>partial void Case(T value);</c> は C# 7.3 から書ける。
/// 予告は 0.6.0 の間続け、次の minor の版で形と診断を消す
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnionPartialConstructorFormAnalyzer : DiagnosticAnalyzer
{
    /// <summary>廃止を予告中の形の診断</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD304",
        title: "廃止を予告中の partial コンストラクタの union 宣言の形",
        messageFormat: "partial コンストラクタで case 型 '{0}' を宣言する形は 0.6.0 から廃止を予告中で、次の minor の版で消える。partial void Case の宣言に書き換える。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>型の宣言の解析の登録</summary>
    /// <param name="context">解析登録 context</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterSymbolAction(Analyze, SymbolKind.NamedType);
    }

    /// <summary>union 型の case 型を宣言する partial コンストラクタの報告</summary>
    /// <param name="context">symbol 解析 context</param>
    private static void Analyze(SymbolAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (!UnionTypeSet.IsUnion(type))
            return;

        foreach (var constructor in UnionDeclarationShape.CaseConstructors(type))
            context.ReportDiagnostic(Diagnostic.Create(Rule, constructor.Locations[0], constructor.Parameters[0].Type.ToDisplayString()));
    }
}
