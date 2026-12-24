using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.ValueObject;

/// <summary>単位の演算を生成できない型に付いた Quantity の標識の検出</summary>
/// <remarks>F# の単位が付く型: 整数・浮動小数点・decimal の型だけ
/// generator が演算子を作らない数でない基底値と ValueObject の無い型での標識の黙った無効
/// Parse が一つに定まらない型の TYPMOD002 への委任</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class QuantityAnalyzer : DiagnosticAnalyzer
{
    /// <summary>数でない基底値を持つ Quantity の診断</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD056",
        title: "数でない基底値を持つ [Quantity] の値オブジェクト",
        messageFormat: "'{0}' に [Quantity] を付けるには、数の型（整数、浮動小数点、decimal）の基底値一つを持つ [ValueObject] の sealed partial class か readonly partial struct にする。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>symbol 解析の登録</summary>
    /// <param name="context">解析登録 context</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var quantity = start.Compilation.GetTypeByMetadataName(
                ValueObjectContract.QuantityAttributeMetadataName
            );
            if (quantity is null)
                return;

            var attribute = start.Compilation.GetTypeByMetadataName(
                ValueObjectContract.AttributeMetadataName
            );
            var result = start.Compilation.GetTypeByMetadataName(
                ValueObjectContract.ResultMetadataName
            );
            start.RegisterSymbolAction(
                symbol => Analyze(symbol, quantity, attribute, result),
                SymbolKind.NamedType
            );
        });
    }

    /// <summary>単位の演算を生成できない型の Quantity の標識の報告</summary>
    /// <param name="context">symbol 解析 context</param>
    /// <param name="quantity">Quantity 属性の定義</param>
    /// <param name="attribute">ValueObject 属性の定義
    /// compilation が解決できなければ null</param>
    /// <param name="result">Result の定義
    /// compilation が解決できなければ null</param>
    private static void Analyze(
        SymbolAnalysisContext context,
        INamedTypeSymbol quantity,
        INamedTypeSymbol? attribute,
        INamedTypeSymbol? result
    )
    {
        var type = (INamedTypeSymbol)context.Symbol;
        var application = ValueObjectContract.Application(type, quantity);
        if (application is null || HasNumberUnderlying(type, attribute, result))
            return;

        var location = application
            .ApplicationSyntaxReference?.GetSyntax(context.CancellationToken)
            .GetLocation()
            ?? type.Locations[0];
        context.ReportDiagnostic(Diagnostic.Create(Rule, location, type.Name));
    }

    /// <summary>単位の演算を生成できる値オブジェクトか TYPMOD002 に任せる型かの判定</summary>
    /// <param name="type">Quantity の標識の付いた型</param>
    /// <param name="attribute">ValueObject 属性の定義
    /// compilation が解決できなければ null</param>
    /// <param name="result">Result の定義
    /// compilation が解決できなければ null</param>
    /// <returns>ValueObject を持ち Parse が一つに定まらないかその引数が数の型の一つだけなら true</returns>
    private static bool HasNumberUnderlying(
        INamedTypeSymbol type,
        INamedTypeSymbol? attribute,
        INamedTypeSymbol? result
    )
    {
        if (ValueObjectContract.Application(type, attribute) is null)
            return false;

        var parse = ValueObjectContract.Parse(type, result);
        return parse is null
            || (
                parse.Parameters.Length == 1
                && ValueObjectContract.IsQuantityNumber(parse.Parameters[0].Type)
            );
    }
}
