using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.NonExhaustive;

/// <summary>外の assembly で NonExhaustive を付けた構造体に当たる型の member の数に依る構築と分解の検出</summary>
/// <remarks>
/// Rust の non_exhaustive の struct の crate の外での構築と field を全て挙げた分解の不可に当たる検査
/// 報告: 構築・with・Deconstruct による位置の pattern と分解・派生
/// 許可: 定義した assembly が用意した生成の method と property の参照
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NonExhaustiveConstructionAnalyzer : DiagnosticAnalyzer
{
    /// <summary>外の非網羅の型の構築と分解の診断</summary>
    internal static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD035",
        title: "外の assembly で NonExhaustive を付けた型の構築と分解",
        messageFormat: "{0} は定義した assembly の外では後から member を足せるので、{1}できない。定義した assembly が用意した生成の method と property を使う。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>構築・with・分解・派生の解析の登録</summary>
    /// <param name="context">解析登録 context</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterOperationAction(AnalyzeCreation, OperationKind.ObjectCreation);
        context.RegisterOperationAction(AnalyzeWith, OperationKind.With);
        context.RegisterOperationAction(AnalyzePattern, OperationKind.RecursivePattern);
        context.RegisterOperationAction(
            AnalyzeDeconstruction,
            OperationKind.DeconstructionAssignment
        );
        context.RegisterSymbolAction(AnalyzeDerivation, SymbolKind.NamedType);
    }

    /// <summary>new による構築の報告</summary>
    /// <param name="context">operation 解析 context</param>
    private static void AnalyzeCreation(OperationAnalysisContext context)
    {
        var creation = (IObjectCreationOperation)context.Operation;
        Report(context, creation.Type, context.Operation.Syntax.GetLocation(), "構築");
    }

    /// <summary>with による複製の報告</summary>
    /// <param name="context">operation 解析 context</param>
    private static void AnalyzeWith(OperationAnalysisContext context)
    {
        var with = (IWithOperation)context.Operation;
        Report(context, with.Operand.Type, context.Operation.Syntax.GetLocation(), "with で複製");
    }

    /// <summary>Deconstruct による位置の pattern の報告</summary>
    /// <param name="context">operation 解析 context</param>
    private static void AnalyzePattern(OperationAnalysisContext context)
    {
        var pattern = (IRecursivePatternOperation)context.Operation;
        if (
            pattern.DeconstructSymbol is null
            || pattern.Syntax
                is not RecursivePatternSyntax { PositionalPatternClause: { } positional }
        )
            return;

        Report(context, pattern.MatchedType, positional.GetLocation(), "位置の pattern で分解");
    }

    /// <summary>Deconstruct による分解の代入の報告</summary>
    /// <param name="context">operation 解析 context</param>
    private static void AnalyzeDeconstruction(OperationAnalysisContext context)
    {
        var deconstruction = (IDeconstructionAssignmentOperation)context.Operation;
        Report(context, deconstruction.Value.Type, context.Operation.Syntax.GetLocation(), "分解");
    }

    /// <summary>閉じていない class からの派生の報告</summary>
    /// <param name="context">symbol 解析 context</param>
    private static void AnalyzeDerivation(SymbolAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (
            type.BaseType is not { } baseType
            || ClosedTypeSet.IsClosedClass(baseType)
            || !NonExhaustiveTypes.IsForeign(baseType, context.Compilation.Assembly)
        )
            return;

        foreach (
            var syntax in type
                .DeclaringSyntaxReferences.Select(reference =>
                    reference.GetSyntax(context.CancellationToken)
                )
                .OfType<TypeDeclarationSyntax>()
        )
        {
            if (syntax.BaseList?.Types.FirstOrDefault() is { } baseSyntax)
                context.ReportDiagnostic(
                    Diagnostic.Create(Rule, baseSyntax.GetLocation(), Name(baseType), "派生")
                );
        }
    }

    /// <summary>構造体に当たる外の型への操作の報告</summary>
    /// <param name="context">operation 解析 context</param>
    /// <param name="type">操作する型
    /// 型が無ければ null</param>
    /// <param name="location">報告する位置</param>
    /// <param name="action">禁じる操作の名前</param>
    private static void Report(
        OperationAnalysisContext context,
        ITypeSymbol? type,
        Location location,
        string action
    )
    {
        if (NonExhaustiveTypes.IsForeignStruct(type, context.Compilation.Assembly))
            context.ReportDiagnostic(Diagnostic.Create(Rule, location, Name(type!), action));
    }

    /// <summary>診断に出す型の名前</summary>
    /// <param name="type">型</param>
    /// <returns>文脈の名前空間を省いた型の名前</returns>
    private static string Name(ITypeSymbol type) =>
        type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
}
