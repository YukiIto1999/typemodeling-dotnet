using System.Linq;
using Microsoft.CodeAnalysis;

namespace TypeModeling.Analyzers.Facts;

/// <summary>定義した assembly の外で後から case と member を足せるとみなす型の判定規則</summary>
/// <remarks>
/// Rust の non_exhaustive が crate の外にだけ効くのと同じ NonExhaustive 属性の定義した assembly の外にだけの効果
/// InternalsVisibleTo の相手も外の扱い
/// 理由: 別の compile
/// </remarks>
internal static class NonExhaustiveTypes
{
    /// <summary>TypeModeling の NonExhaustive 属性の metadata 名</summary>
    internal const string NonExhaustiveAttributeMetadataName =
        "TypeModeling.Domain.NonExhaustiveAttribute";

    /// <summary>属性を持つ型が外の assembly の定義かの判定</summary>
    /// <param name="type">判定対象の型
    /// 型が無ければ null</param>
    /// <param name="assembly">解析する compilation の assembly</param>
    /// <returns>元定義が NonExhaustive 属性を持ち assembly の外で定義されていれば true</returns>
    internal static bool IsForeign(ITypeSymbol? type, IAssemblySymbol assembly) =>
        type?.OriginalDefinition is INamedTypeSymbol definition
        && !SymbolEqualityComparer.Default.Equals(definition.ContainingAssembly, assembly)
        && definition
            .GetAttributes()
            .Any(attribute =>
                attribute.AttributeClass?.ToDisplayString() == NonExhaustiveAttributeMetadataName
            );

    /// <summary>外での構築を禁じる構造体に当たる型かの判定</summary>
    /// <param name="type">構築する型
    /// 型が無ければ null</param>
    /// <param name="assembly">解析する compilation の assembly</param>
    /// <returns>外の assembly で属性を付けた抽象でも static でもなく閉じた class でも union 型でもない class か struct のときの true</returns>
    internal static bool IsForeignStruct(ITypeSymbol? type, IAssemblySymbol assembly) =>
        type
            is INamedTypeSymbol
            {
                TypeKind: TypeKind.Class or TypeKind.Struct,
                IsAbstract: false,
                IsStatic: false
            }
        && !ClosedTypeSet.IsClosedClass(type)
        && !UnionTypeSet.IsUnion(type)
        && IsForeign(type, assembly);
}
