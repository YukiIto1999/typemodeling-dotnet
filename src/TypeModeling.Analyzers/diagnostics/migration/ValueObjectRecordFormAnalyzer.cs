using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>撤去した [ValueObject&lt;T&gt;] を付けた record の値オブジェクトの形の報告</summary>
/// <remarks>
/// C# 7.3 から書ける同じ意味の [ValueObject] の sealed partial class
/// 自身の型を返す Parse と generator が足す等価と JSON の変換
/// 0.6.0 での形の生成の撤去と残った宣言の error と code fix による移行
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ValueObjectRecordFormAnalyzer : DiagnosticAnalyzer
{
    /// <summary>撤去した形の診断</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD305",
        title: "撤去した [ValueObject<T>] の record の値オブジェクトの形",
        messageFormat: "[ValueObject<T>] の record で値オブジェクト '{0}' を宣言する形は 0.6.0 で撤去した。[ValueObject] の sealed partial class に書き換える。",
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
        context.RegisterCompilationStartAction(start =>
        {
            if (
                start.Compilation.GetTypeByMetadataName(
                    ValueObjectContract.RecordFormAttributeMetadataName
                ) is
                { } recordForm
            )
                start.RegisterSymbolAction(
                    symbol => Analyze(symbol, recordForm),
                    SymbolKind.NamedType
                );
        });
    }

    /// <summary>[ValueObject&lt;T&gt;] を付けた record の属性を付けた宣言の型名への報告</summary>
    /// <param name="context">symbol 解析 context</param>
    /// <param name="recordForm">旧形の ValueObject 属性の定義</param>
    private static void Analyze(SymbolAnalysisContext context, INamedTypeSymbol recordForm)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (
            type is not { IsRecord: true, TypeKind: TypeKind.Class }
            || ValueObjectContract.Marker(type, recordForm) is not { } marker
        )
            return;

        var location = marker
            .Application.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken)
            .Parent?.Parent
            is TypeDeclarationSyntax declaration
            ? declaration.Identifier.GetLocation()
            : type.Locations.FirstOrDefault();
        context.ReportDiagnostic(Diagnostic.Create(Rule, location, type.Name));
    }
}
