using Microsoft.CodeAnalysis;

namespace TypeModeling.Analyzers.Facts;

/// <summary>TypeModeling.Domain の型の判定</summary>
internal static class DomainType
{
    /// <summary>Never の metadata 名</summary>
    internal const string NeverMetadataName = "Never";

    /// <summary>NonEmptyList の metadata 名</summary>
    internal const string NonEmptyListMetadataName = "NonEmptyList`1";

    /// <summary>TypeModeling.Domain の名前空間の直下の型かの判定</summary>
    /// <param name="type">判定対象の型
    /// 型のない式なら null</param>
    /// <param name="metadataName">型引数の数を含む metadata 名</param>
    /// <returns>TypeModeling.Domain の直下でその metadata 名を持つ型かその構築形のときの true</returns>
    internal static bool Is(ITypeSymbol? type, string metadataName) =>
        type is INamedTypeSymbol { ContainingType: null } named
        && named.OriginalDefinition.MetadataName == metadataName
        && named.ContainingNamespace
            is {
                Name: "Domain",
                ContainingNamespace:
                { Name: "TypeModeling", ContainingNamespace.IsGlobalNamespace: true }
            };
}
