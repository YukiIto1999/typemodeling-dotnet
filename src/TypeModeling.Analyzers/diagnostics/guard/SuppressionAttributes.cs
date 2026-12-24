using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TypeModeling.Analyzers.Diagnostics.Guard;

/// <summary>TypeModeling の診断を抑止する SuppressMessage と UnconditionalSuppressMessage の検出</summary>
/// <remarks>
/// その範囲で約束を黙って外す型や member に付けた局所の抑止と Scope と Target で範囲を絞った抑止の報告
/// </remarks>
internal static class SuppressionAttributes
{
    /// <summary>抑止の属性の型名</summary>
    private static readonly string[] AttributeNames =
    [
        "System.Diagnostics.CodeAnalysis.SuppressMessageAttribute",
        "System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessageAttribute",
    ];

    /// <summary>抑止する診断の ID を受け取る constructor の引数の位置</summary>
    private const int CheckIdIndex = 1;

    /// <summary>抑止する診断の ID を受け取る constructor の引数の名前</summary>
    private const string CheckIdName = "checkId";

    /// <summary>assembly と module に付けた抑止の取り出し</summary>
    /// <param name="compilation">検査する compilation</param>
    /// <param name="cancellationToken">中止 token</param>
    /// <returns>抑止している診断の ID・属性の名前・属性の位置</returns>
    /// <remarks>生成された source に置いた属性も含む compilation の属性としての数え方</remarks>
    internal static IEnumerable<(string Id, string Name, Location Location)> FindAssemblyWide(
        Compilation compilation,
        CancellationToken cancellationToken
    )
    {
        var attributes = compilation
            .Assembly.GetAttributes()
            .Concat(compilation.SourceModule.GetAttributes());
        foreach (var attribute in attributes)
        {
            if (
                !IsSuppression(attribute.AttributeClass)
                || attribute.ConstructorArguments.Length <= CheckIdIndex
                || attribute.ConstructorArguments[CheckIdIndex].Value is not string checkId
            )
                continue;

            var id = Id(checkId);
            if (GuardedDiagnostics.IsGuarded(id))
                yield return (
                    id,
                    Display(attribute.AttributeClass!),
                    attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken).GetLocation()
                        ?? Location.None
                );
        }
    }

    /// <summary>型・member・引数などに付けた抑止の報告</summary>
    /// <param name="attribute">検査する属性</param>
    /// <param name="model">属性を含む syntax tree の semantic model</param>
    /// <param name="report">位置と message を受け取る処理</param>
    /// <param name="cancellationToken">中止 token</param>
    /// <remarks>
    /// assembly と module に付けた属性の <see cref="FindAssemblyWide"/> による数え方
    /// TYPMOD022 自身を挙げる属性の範囲の外の Location.None への報告
    /// 理由: その属性によるその範囲の報告の全ての抑止
    /// </remarks>
    internal static void Scan(
        AttributeSyntax attribute,
        SemanticModel model,
        Action<Location, string> report,
        CancellationToken cancellationToken
    )
    {
        if (
            IsAssemblyOrModule(attribute)
            || CheckIdArgument(attribute) is not { } argument
            || model.GetConstantValue(argument.Expression, cancellationToken).Value
                is not string checkId
        )
            return;

        var id = Id(checkId);
        if (
            !GuardedDiagnostics.IsGuarded(id)
            || model.GetSymbolInfo(attribute, cancellationToken).Symbol
                is not IMethodSymbol constructor
            || !IsSuppression(constructor.ContainingType)
        )
            return;

        var location = attribute.GetLocation();
        var line = location.GetLineSpan().StartLinePosition.Line + 1;
        report(
            string.Equals(
                id,
                DiagnosticGuardAnalyzer.DiagnosticId,
                StringComparison.OrdinalIgnoreCase
            )
                ? Location.None
                : location,
            $"{Path.GetFileName(attribute.SyntaxTree.FilePath)} の {line} 行目の {Display(constructor.ContainingType)} が '{id}' を抑止している"
        );
    }

    /// <summary>assembly か module に付けた属性かの判定</summary>
    /// <param name="attribute">属性</param>
    /// <returns>assembly か module を対象にする場合に true</returns>
    private static bool IsAssemblyOrModule(AttributeSyntax attribute) =>
        attribute.Parent is AttributeListSyntax { Target: { } target }
        && (
            target.Identifier.IsKind(SyntaxKind.AssemblyKeyword)
            || target.Identifier.IsKind(SyntaxKind.ModuleKeyword)
        );

    /// <summary>抑止の属性の型かの判定</summary>
    /// <param name="type">属性の型</param>
    /// <returns>SuppressMessage か UnconditionalSuppressMessage の場合に true</returns>
    private static bool IsSuppression(INamedTypeSymbol? type) =>
        type is not null && Array.IndexOf(AttributeNames, type.ToDisplayString()) >= 0;

    /// <summary>抑止の属性を source に書く名前</summary>
    /// <param name="type">抑止の属性の型</param>
    /// <returns>末尾の Attribute を除いた型名</returns>
    private static string Display(INamedTypeSymbol type) =>
        type.Name.Substring(0, type.Name.Length - nameof(Attribute).Length);

    /// <summary>抑止する診断の ID を渡す引数の取り出し</summary>
    /// <param name="attribute">属性</param>
    /// <returns>checkId の引数
    /// 無ければ null</returns>
    /// <remarks>名前を付けた引数は名前・付けない引数は位置による constructor の引数への対応</remarks>
    private static AttributeArgumentSyntax? CheckIdArgument(AttributeSyntax attribute)
    {
        if (attribute.ArgumentList is not { } list)
            return null;

        var named = list.Arguments.FirstOrDefault(argument =>
            argument.NameColon?.Name.Identifier.ValueText == CheckIdName
        );
        if (named is not null)
            return named;

        var constructorArguments = list
            .Arguments.Where(argument => argument.NameEquals is null)
            .ToArray();
        return
            constructorArguments.Length > CheckIdIndex
            && constructorArguments[CheckIdIndex].NameColon is null
            ? constructorArguments[CheckIdIndex]
            : null;
    }

    /// <summary>checkId の値からの診断の ID の取り出し</summary>
    /// <param name="checkId">"ID:説明" の形の値</param>
    /// <returns>診断の ID</returns>
    private static string Id(string checkId) => checkId.Split(':')[0].Trim();
}
