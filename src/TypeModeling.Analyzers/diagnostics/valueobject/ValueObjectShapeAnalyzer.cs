using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.ValueObject;

/// <summary>ValueObject の型の宣言の形の検出</summary>
/// <remarks>generator は別の generator の出力を見られないので、別の generator の出力と生成 code の印を付けた手書きの code を含む最終の compilation を解析し、generator が出力する private コンストラクタだけを署名で一意に許す検査範囲</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ValueObjectShapeAnalyzer : DiagnosticAnalyzer
{
    /// <summary>ValueObject の宣言の形の診断</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD023",
        title: "ValueObject の宣言の形が不適合",
        messageFormat: "型 {0} は検証を経ずに構築も書込もできない宣言にする。基底型のない sealed partial class か readonly partial struct とし、外側の型も partial にし、コンストラクタ、生成する Value と field の property、書き込める field、property、indexer を宣言しない。{1}",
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
        context.ConfigureGeneratedCodeAnalysis(
            GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics
        );
        context.RegisterCompilationStartAction(start =>
        {
            var attribute = start.Compilation.GetTypeByMetadataName(ValueObjectContract.AttributeMetadataName);
            var recordForm = start.Compilation.GetTypeByMetadataName(ValueObjectContract.RecordFormAttributeMetadataName);
            if (attribute is null && recordForm is null)
                return;

            var result = start.Compilation.GetTypeByMetadataName(ValueObjectContract.ResultMetadataName);
            start.RegisterSymbolAction(
                symbol => AnalyzeType(symbol, attribute, recordForm, result),
                SymbolKind.NamedType
            );
        });
    }

    /// <summary>ValueObject 属性を付けた型の宣言の形の報告</summary>
    /// <param name="context">symbol 解析 context</param>
    /// <param name="attribute">ValueObject 属性の定義。compilation が解決できなければ null</param>
    /// <param name="recordForm">旧形の ValueObject 属性の定義。compilation が解決できなければ null</param>
    /// <param name="result">Result の定義。compilation が解決できなければ null</param>
    private static void AnalyzeType(
        SymbolAnalysisContext context,
        INamedTypeSymbol? attribute,
        INamedTypeSymbol? recordForm,
        INamedTypeSymbol? result
    )
    {
        if (context.Symbol is not INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct } type)
            return;

        if (Marker(type, attribute, recordForm, result) is not { } marker)
            return;

        var (application, fields, generated, isRecordForm) = marker;
        var violations = ValueObjectShape.Violations(type, fields, generated, isRecordForm);
        if (violations.Length == 0)
            return;

        context.ReportDiagnostic(
            Diagnostic.Create(
                Rule,
                DeclarationLocation(type, application, context.CancellationToken),
                type.Name,
                violations
            )
        );
    }

    /// <summary>型に付いた ValueObject 属性の適用と基底型の取得</summary>
    /// <param name="type">属性を探す型</param>
    /// <param name="attribute">ValueObject 属性の定義。compilation が解決できなければ null</param>
    /// <param name="recordForm">旧形の ValueObject 属性の定義。compilation が解決できなければ null</param>
    /// <param name="result">Result の定義。compilation が解決できなければ null</param>
    /// <returns>属性の適用、基底型か field の型の列（Parse が定まらなければ null）、生成する property の名前、旧形かの組。どちらの属性も無ければ null</returns>
    private static (AttributeData Application, IReadOnlyList<ITypeSymbol>? Fields, IEnumerable<string> Generated, bool RecordForm)? Marker(
        INamedTypeSymbol type,
        INamedTypeSymbol? attribute,
        INamedTypeSymbol? recordForm,
        INamedTypeSymbol? result
    )
    {
        if (ValueObjectContract.Application(type, attribute) is { } declared)
        {
            var parse = ValueObjectContract.Parse(type, result);
            return parse is null
                ? (declared, null, [ValueObjectContract.ValueName], false)
                : (declared, parse.Parameters.Select(static parameter => parameter.Type).ToArray(), ValueObjectContract.GeneratedPropertyNames(parse), false);
        }

        return recordForm is not null && ValueObjectContract.Marker(type, recordForm) is { } marker
            ? (marker.Application, [marker.Underlying], [ValueObjectContract.ValueName], true)
            : null;
    }

    /// <summary>ValueObject 属性を付けた宣言の型名の位置の取得</summary>
    /// <param name="type">値オブジェクト型</param>
    /// <param name="application">ValueObject 属性の適用</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>属性を付けた宣言の型名の位置であり、見つからなければ型の最初の宣言の位置</returns>
    private static Location? DeclarationLocation(
        INamedTypeSymbol type,
        AttributeData application,
        CancellationToken cancellationToken
    ) =>
        application.ApplicationSyntaxReference?.GetSyntax(cancellationToken).Parent?.Parent
            is TypeDeclarationSyntax declaration
            ? declaration.Identifier.GetLocation()
            : type.Locations.FirstOrDefault();
}
