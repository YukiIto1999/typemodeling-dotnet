using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>C# 9 の record に書き換えられる [Equatable] の class とそれを case に持つ閉じた class の報告</summary>
/// <remarks>
/// [Equatable] の generator と同じ構造の等価・同じ順の表示・with 式による複製を言語で持つ record
/// 生成した With の method に当たる with 式
/// get だけの property とそれを代入するだけのコンストラクタに当たる位置引数
/// 閉じた class とその全ての case の閉じた class への一つの報告
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EquatableClassAnalyzer : DiagnosticAnalyzer
{
    /// <summary>record に書き換えられる class の診断</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD325",
        title: "C# 9 の record に書き換えられる [Equatable] の class とそれを case に持つ閉じた class",
        messageFormat: "{0} は、get だけの property を位置引数にした C# 9 の record に書き換えられる。生成した With の method の呼び出しは with 式になる。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Info,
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

    /// <summary>書き換えられる class の利用者が書いた宣言の型名への報告</summary>
    /// <param name="context">symbol 解析 context</param>
    private static void Analyze(SymbolAnalysisContext context)
    {
        var targets = EquatableRecordShape.Targets(
            (INamedTypeSymbol)context.Symbol,
            context.Compilation,
            context.CancellationToken
        );
        if (targets.IsEmpty)
            return;

        var root = targets[0];
        context.ReportDiagnostic(
            Diagnostic.Create(
                Rule,
                root.Declaration.Identifier.GetLocation(),
                ClosedTypeSet.IsClosedClass(root.Type)
                    ? $"閉じた class '{root.Type.Name}' と [Equatable] の case"
                    : $"[Equatable] の class '{root.Type.Name}'"
            )
        );
    }
}
