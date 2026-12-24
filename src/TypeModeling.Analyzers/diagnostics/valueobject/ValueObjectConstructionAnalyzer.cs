using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.ValueObject;

/// <summary>ValueObject の型を自身の宣言の外で new で構築する式の検出</summary>
/// <remarks>別の generator の出力と生成 code の印を付けた手書きの code を含めた解析
/// 許す構築の検査範囲: 値オブジェクト自身の member（Parse・旧形の生成する Create・手書きと別の generator が足した partial の member・その中の lambda と初期化子）の中の構築だけ
/// 最終の compilation で宣言の出どころを区別できないことによる partial の全ての宣言の値オブジェクト自身としての扱い
/// 自身の member に含めない入れ子の型
/// new を使わない構築の経路を塞ぐコンストラクタの宣言の禁止
/// struct の引数なしの new の TYPMOD032 による扱い</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ValueObjectConstructionAnalyzer : DiagnosticAnalyzer
{
    /// <summary>値オブジェクトの new による構築の診断</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD024",
        title: "値オブジェクトの宣言の外での new による構築",
        messageFormat: "値オブジェクト '{0}' を自身の宣言の外で new で構築すると Parse の検証を迂回する。Parse を呼び（旧形の record では Create を呼び、複製を with で作り）、失敗しない組み立ては値オブジェクト自身の member に置く。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>operation 解析の登録</summary>
    /// <param name="context">解析登録 context</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(
            GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics
        );
        context.RegisterCompilationStartAction(start =>
        {
            if (
                start.Compilation.GetTypeByMetadataName(ValueObjectContract.AttributeMetadataName)
                is not { } attribute
            )
                return;

            start.RegisterOperationAction(
                operation => AnalyzeCreation(operation, attribute),
                OperationKind.ObjectCreation
            );
        });
    }

    /// <summary>値オブジェクト自身の member の外で値オブジェクトを構築する new 式の報告</summary>
    /// <param name="context">operation 解析 context</param>
    /// <param name="attribute">ValueObject 属性の定義</param>
    private static void AnalyzeCreation(
        OperationAnalysisContext context,
        INamedTypeSymbol attribute
    )
    {
        if (
            context.Operation
                is not IObjectCreationOperation { Type: INamedTypeSymbol type } creation
            || (type.IsValueType && creation.Arguments.IsEmpty)
            || ValueObjectContract.Application(type.OriginalDefinition, attribute) is null
            || SymbolEqualityComparer.Default.Equals(
                context.ContainingSymbol.ContainingType?.OriginalDefinition,
                type.OriginalDefinition
            )
        )
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, creation.Syntax.GetLocation(), type.Name));
    }
}
