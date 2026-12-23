using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace TypeModeling.Analyzers.Facts;

/// <summary>値を持たない型の判定規則</summary>
/// <remarks>
/// 値を持たない型: Never と全ての構築の経路が値を持たない引数を要する class と struct
/// struct の既定値と引数のない構築の値を持つ経路からの除外
/// 理由: TYPMOD029 による禁止
/// Never でない参照型の引数の値を持つ扱い
/// 理由: null を受ける引数
/// </remarks>
public static class Uninhabited
{
    /// <summary>値を持たない型の判定</summary>
    /// <param name="type">判定対象の型
    /// 型のない式なら null</param>
    /// <returns>Never か全ての constructor が値を持たない引数を持つ型のときの true</returns>
    public static bool Is(ITypeSymbol? type) =>
        Is(type, ImmutableHashSet.Create<INamedTypeSymbol>(SymbolEqualityComparer.Default));

    /// <summary>Never の判定</summary>
    /// <param name="type">判定対象の型
    /// 型のない式なら null</param>
    /// <returns>TypeModeling.Domain.Never なら true</returns>
    internal static bool IsNever(ITypeSymbol? type) =>
        DomainType.Is(type, DomainType.NeverMetadataName);

    /// <summary>判定中の型を辿りながらの値を持たない型の判定</summary>
    /// <param name="type">判定対象の型</param>
    /// <param name="visiting">判定の途中にある外側の型</param>
    /// <returns>値を持たない型なら true</returns>
    /// <remarks>判定の途中にある型を引数に取る constructor での値の作成の不可
    /// 理由: その型の値の先の必要</remarks>
    private static bool Is(ITypeSymbol? type, ImmutableHashSet<INamedTypeSymbol> visiting)
    {
        if (IsNever(type))
            return true;

        if (
            type
                is not INamedTypeSymbol
                {
                    IsAbstract: false,
                    TypeKind: TypeKind.Class or TypeKind.Struct,
                } named
            || named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
        )
            return false;

        if (visiting.Contains(named))
            return true;

        var constructors = named
            .InstanceConstructors.Where(constructor => IsConstructionPath(named, constructor))
            .ToArray();
        var inner = visiting.Add(named);
        return constructors.Length > 0
            && constructors.All(constructor =>
                constructor.Parameters.Any(parameter =>
                    IsUninhabitedArgument(parameter.Type, inner)
                )
            );
    }

    /// <summary>値を作る経路に数える constructor かの判定</summary>
    /// <param name="type">constructor を持つ型</param>
    /// <param name="constructor">判定する constructor</param>
    /// <returns>struct の暗黙の引数なしの constructor と record の複製の constructor でなければ true</returns>
    /// <remarks>record の複製の constructor は値を新たに作る経路の対象外
    /// 理由: 同じ型の値の先の必要</remarks>
    private static bool IsConstructionPath(INamedTypeSymbol type, IMethodSymbol constructor) =>
        !(type.IsValueType && constructor.IsImplicitlyDeclared && constructor.Parameters.IsEmpty)
        && !(
            type.IsRecord
            && constructor.Parameters.Length == 1
            && SymbolEqualityComparer.Default.Equals(constructor.Parameters[0].Type, type)
        );

    /// <summary>引数の型が値を渡せない型かの判定</summary>
    /// <param name="type">constructor の引数の型</param>
    /// <param name="visiting">判定の途中にある型</param>
    /// <returns>Never か値を持たない struct のときの true
    /// 他の参照型は null を渡せるので false</returns>
    private static bool IsUninhabitedArgument(
        ITypeSymbol type,
        ImmutableHashSet<INamedTypeSymbol> visiting
    ) =>
        IsNever(type)
        || (type.IsValueType && type.TypeKind != TypeKind.TypeParameter && Is(type, visiting));
}
