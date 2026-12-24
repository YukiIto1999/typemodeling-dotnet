using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Analyzers.Facts;
using TypeModeling.Analyzers.Generation.Union;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>撤去した partial コンストラクタで case 型を並べる union 宣言の形の報告</summary>
/// <remarks>
/// partial コンストラクタを書ける版: C# 14 だけ
/// 同じ意味の <c>partial void Case(T value);</c> を書ける版: C# 7.3 から
/// 0.6.0 での形の生成の撤去と残った宣言の error と code fix による移行
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnionPartialConstructorFormAnalyzer : DiagnosticAnalyzer
{
    /// <summary>撤去した形の診断</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD304",
        title: "撤去した partial コンストラクタの union 宣言の形",
        messageFormat: "partial コンストラクタで case 型 '{0}' を宣言する形は 0.6.0 で撤去した。partial void Case の宣言に書き換える。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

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

        foreach (var constructor in CaseConstructors(type))
            context.ReportDiagnostic(
                Diagnostic.Create(
                    Rule,
                    constructor.Locations[0],
                    constructor.Parameters[0].Type.ToDisplayString()
                )
            );
    }

    /// <summary>case 型を宣言する撤去した形の partial コンストラクタ</summary>
    /// <param name="type">union 型</param>
    /// <returns>引数を一つだけ持つ partial コンストラクタの宣言</returns>
    public static ImmutableArray<IMethodSymbol> CaseConstructors(INamedTypeSymbol type) =>
        [
            .. type.InstanceConstructors.Where(constructor =>
                constructor is { Parameters.Length: 1, IsPartialDefinition: true }
            ),
        ];

    /// <summary>同じ型の移行先の形の case の宣言</summary>
    /// <param name="type">union 型</param>
    /// <returns>case 型を宣言する partial void Case の宣言</returns>
    public static ImmutableArray<IMethodSymbol> CaseMethods(INamedTypeSymbol type) =>
        UnionDeclarationShape.CaseMethods(type);

    /// <summary>union の generator が足した source かの判定</summary>
    /// <param name="tree">判定対象の tree</param>
    /// <returns>union の member を足す生成 source のときの true</returns>
    public static bool IsGeneratedUnionSource(SyntaxTree tree) =>
        tree.FilePath.EndsWith(UnionDeclarationShape.SourceSuffix, System.StringComparison.Ordinal);
}
