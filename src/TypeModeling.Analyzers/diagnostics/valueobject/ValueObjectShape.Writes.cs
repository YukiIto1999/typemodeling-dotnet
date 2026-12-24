using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TypeModeling.Analyzers.Diagnostics.ValueObject;

/// <summary>値オブジェクトの宣言が持つ書き込みの経路の検査</summary>
internal static partial class ValueObjectShape
{
    /// <summary>書き込める instance の field と property と indexer の理由</summary>
    /// <param name="type">値オブジェクト型</param>
    /// <returns>書き込める状態ごとの理由</returns>
    private static IEnumerable<string> WritableStateViolations(INamedTypeSymbol type) =>
        type.GetMembers()
            .OfType<IFieldSymbol>()
            .Where(IsWritableField)
            .Select(field => "書き込める field " + field.Name + " を宣言している。")
            .Concat(
                type.GetMembers()
                    .OfType<IPropertySymbol>()
                    .Where(IsWritableProperty)
                    .Select(WritablePropertyReason)
            );

    /// <summary>readonly でない instance field の判定</summary>
    /// <param name="field">検査対象の field</param>
    /// <returns>手書きの書き込める instance field の場合に true</returns>
    private static bool IsWritableField(IFieldSymbol field) =>
        !field.IsStatic && !field.IsConst && !field.IsReadOnly && field.AssociatedSymbol is null;

    /// <summary>set か init の accessor を持つ instance の property か indexer の判定</summary>
    /// <param name="property">検査対象の property</param>
    /// <returns>property か indexer の宣言を持つ書き込める instance property の場合に true</returns>
    private static bool IsWritableProperty(IPropertySymbol property) =>
        !property.IsStatic
        && property.SetMethod is not null
        && property.DeclaringSyntaxReferences.Any(reference =>
            reference.GetSyntax() is PropertyDeclarationSyntax or IndexerDeclarationSyntax
        );

    /// <summary>書き込める property か indexer の理由</summary>
    /// <param name="property">書き込める property か indexer</param>
    /// <returns>property の名前か indexer の引数型を含む理由</returns>
    private static string WritablePropertyReason(IPropertySymbol property) =>
        property.IsIndexer
            ? "set か init を持つ indexer this["
                + ParameterTypes(property.Parameters)
                + "] を宣言している。"
            : "set か init を持つ property " + property.Name + " を宣言している。";
}
