using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace TypeModeling.Analyzers.Facts;

/// <summary>実行時に Comparer&lt;T&gt;.Default が順序を持つ型の判定</summary>
internal static class Comparability
{
    /// <summary>実行時に Comparer&lt;T&gt;.Default が比べられる型かの判定</summary>
    /// <param name="type">比べる型</param>
    /// <returns>値を持たない型・enum・IComparable か IComparable&lt;自身&gt; を実装する型・比較を制約に持つ型引数・比較できる要素の Result・Option・Nullable・tuple なら true</returns>
    internal static bool Comparable(ITypeSymbol type) =>
        type switch
        {
            { TypeKind: TypeKind.Enum or TypeKind.Error or TypeKind.Dynamic } => true,
            ITypeParameterSymbol parameter => parameter.ConstraintTypes.Any(Comparable),
            INamedTypeSymbol named when IsResultOrOption(named) || IsComposite(named) => Arguments(
                    named
                )
                .All(Comparable),
            _ when Uninhabited.Is(type) => true,
            _ => IsComparableInterface(type)
                || type.AllInterfaces.Any(contract =>
                    IsComparableInterface(contract) && ComparesItself(contract, type)
                ),
        };

    /// <summary>IComparable か IComparable&lt;T&gt; かの判定</summary>
    /// <param name="type">判定対象の型</param>
    /// <returns>System.IComparable か System.IComparable&lt;T&gt; なら true</returns>
    internal static bool IsComparableInterface(ITypeSymbol type) =>
        FullName(type) is "System.IComparable" or "System.IComparable`1";

    /// <summary>Result か Option かの判定</summary>
    /// <param name="type">判定対象の型</param>
    /// <returns>TypeModeling.Domain の Result か Option なら true</returns>
    internal static bool IsResultOrOption(INamedTypeSymbol type) =>
        DomainType.Is(type, "Result`2") || DomainType.Is(type, "Option`1");

    /// <summary>要素の比較で比べる型かの判定</summary>
    /// <param name="type">判定対象の型</param>
    /// <returns>Nullable・ValueTuple・System.Tuple なら true</returns>
    internal static bool IsComposite(INamedTypeSymbol type) =>
        type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
        || type.IsTupleType
        || (
            type.Name == "Tuple"
            && type.IsGenericType
            && type.ContainingNamespace
                is { Name: "System", ContainingNamespace.IsGlobalNamespace: true }
        );

    /// <summary>名前空間を含む metadata 名</summary>
    /// <param name="type">判定対象の型</param>
    /// <returns>入れ子でない名前付きの型なら「名前空間.metadata 名」・それ以外は null</returns>
    internal static string? FullName(ITypeSymbol? type) =>
        type is INamedTypeSymbol { ContainingType: null, ContainingNamespace: { } container } named
            ? container.ToDisplayString() + "." + named.MetadataName
            : null;

    /// <summary>要素の型</summary>
    /// <param name="type">Result・Option・Nullable か tuple</param>
    /// <returns>型引数
    /// 名前付きの tuple は基の ValueTuple の型引数</returns>
    internal static ImmutableArray<ITypeSymbol> Arguments(INamedTypeSymbol type) =>
        (type.TupleUnderlyingType ?? type).TypeArguments;

    /// <summary>実装した比較の interface が型自身を比べるかの判定</summary>
    /// <param name="contract">IComparable か IComparable&lt;T&gt;</param>
    /// <param name="type">実装する型</param>
    /// <returns>非 generic の IComparable か IComparable&lt;型自身&gt; なら true</returns>
    private static bool ComparesItself(INamedTypeSymbol contract, ITypeSymbol type) =>
        !contract.IsGenericType
        || SymbolEqualityComparer.Default.Equals(contract.TypeArguments[0], type);
}
