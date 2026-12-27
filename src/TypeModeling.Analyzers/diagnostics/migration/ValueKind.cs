using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>照合する値の種類</summary>
/// <param name="Type">値の型
/// null の値と組なら null</param>
/// <param name="Elements">組の要素ごとの種類
/// 組でなければ空</param>
internal sealed record ValueKind(ITypeSymbol? Type, ImmutableArray<ValueKind> Elements)
{
    /// <summary>組の値を分ける種類の数の上限</summary>
    private const int Limit = 1024;

    /// <summary>null の値</summary>
    private static readonly ValueKind Null = new(null, []);

    /// <summary>null の値かの判定</summary>
    internal bool IsNull => Type is null && Elements.IsEmpty;

    /// <summary>null でない型の値</summary>
    /// <param name="type">値の型</param>
    /// <returns>Nullable の包みを除いた型の値</returns>
    internal static ValueKind Of(ITypeSymbol type) => new(TypeLineage.WithoutNullable(type), []);

    /// <summary>型の値が取る種類</summary>
    /// <param name="type">照合する値の型</param>
    /// <returns>union なら case 型ごとの値と null
    /// 他は型の値と null を取るときの null</returns>
    internal static ImmutableArray<ValueKind> All(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol union && UnionTypeSet.IsUnion(union))
            return [.. UnionTypeSet.CaseTypes(union).Select(Of), Null];

        return
            type.IsValueType
            && SymbolEqualityComparer.Default.Equals(TypeLineage.WithoutNullable(type), type)
            ? [Of(type)]
            : [Of(type), Null];
    }

    /// <summary>要素の種類の全ての組み合わせの組</summary>
    /// <param name="elements">要素の位置ごとの種類</param>
    /// <returns>組の種類
    /// 上限を超えるなら空</returns>
    internal static ImmutableArray<ValueKind> Tuples(
        IEnumerable<ImmutableArray<ValueKind>> elements
    )
    {
        ImmutableArray<ImmutableArray<ValueKind>> tuples =
        [
            [],
        ];
        foreach (var kinds in elements)
        {
            if (tuples.Length * kinds.Length > Limit)
                return [];

            tuples = [.. tuples.SelectMany(tuple => kinds.Select(tuple.Add))];
        }

        return [.. tuples.Select(tuple => new ValueKind(null, tuple))];
    }
}
