using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>C# 15 の closed に書き換えられる [Closed] abstract の class と record の報告</summary>
/// <remarks>
/// 言語の closed の暗黙の abstract と [Closed] と同じ派生の集合による網羅
/// 報告の対象外: TYPMOD003 の誤りの abstract を書かない [Closed] の class
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ClosedClassMigrationAnalyzer : DiagnosticAnalyzer
{
    /// <summary>closed に書き換えられる宣言の診断</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD303",
        title: "C# 15 の closed に書き換えられる [Closed] abstract の宣言",
        messageFormat: "[Closed] abstract の '{0}' は C# 15 の closed で宣言できる。[Closed] と abstract を外し、closed を付ける。",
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

    /// <summary>C# 15 の版で宣言した [Closed] abstract の class の Closed 属性の位置への報告</summary>
    /// <param name="context">symbol 解析 context</param>
    private static void Analyze(SymbolAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (
            !ClosedTypeSet.IsClosedByAttribute(type)
            || ClosedAttribute(type)?.ApplicationSyntaxReference is not { } attribute
            || !CSharp15.HasClosed(attribute.SyntaxTree)
            || !type.DeclaringSyntaxReferences.Any(reference =>
                IsAbstractDeclaration(reference.GetSyntax(context.CancellationToken))
            )
        )
            return;

        context.ReportDiagnostic(
            Diagnostic.Create(
                Rule,
                attribute.GetSyntax(context.CancellationToken).GetLocation(),
                type.Name
            )
        );
    }

    /// <summary>型が source に書いた Closed 属性</summary>
    /// <param name="type">Closed 属性を持つ class</param>
    /// <returns>Closed 属性の適用</returns>
    private static AttributeData? ClosedAttribute(INamedTypeSymbol type) =>
        type.GetAttributes()
            .FirstOrDefault(attribute =>
                attribute.AttributeClass?.ToDisplayString()
                == ClosedTypeSet.ClosedAttributeMetadataName
            );

    /// <summary>abstract を書いた型の宣言かの判定</summary>
    /// <param name="declaration">型の宣言の一つ</param>
    /// <returns>abstract の修飾子を持つ class か record の宣言なら true</returns>
    private static bool IsAbstractDeclaration(SyntaxNode declaration) =>
        declaration is TypeDeclarationSyntax typeDeclaration
        && typeDeclaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.AbstractKeyword));
}
