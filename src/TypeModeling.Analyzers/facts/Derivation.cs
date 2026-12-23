using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using static TypeModeling.Analyzers.Facts.ValueObjectContract;

namespace TypeModeling.Analyzers.Facts;

/// <summary>値オブジェクト以外で等価と順序を導く宣言と導出に使う状態</summary>
public static class Derivation
{
    /// <summary>型に付けた生成の属性の判定
    /// generic の属性の metadata 名での区別</summary>
    public static bool Has(INamedTypeSymbol type, string attribute) =>
        type.GetAttributes().Any(data => Comparability.FullName(data.AttributeClass) == attribute);

    /// <summary>値オブジェクトの generator に任せる宣言かの判定</summary>
    internal static bool IsValueObject(INamedTypeSymbol type) => Has(type, AttributeMetadataName);

    /// <summary>record の等価を使わず自身の状態から等価を作る型の判定</summary>
    internal static bool GeneratesEquality(INamedTypeSymbol type) =>
        !type.IsRecord
        && !type.IsAbstract
        && !ClosedTypeSet.IsClosedClass(type)
        && !UnionTypeSet.IsUnion(type);

    /// <summary>自身の instance の field
    /// 自動実装の property の暗黙の field としての一度だけの数え上げ</summary>
    internal static IEnumerable<IFieldSymbol> Fields(INamedTypeSymbol type) =>
        type.GetMembers().OfType<IFieldSymbol>().Where(field => !field.IsStatic);

    /// <summary>入れ子の case の状態を閉じた型から読み出せるかの判定</summary>
    internal static bool Readable(
        IFieldSymbol field,
        INamedTypeSymbol root,
        Compilation compilation
    ) =>
        compilation.IsSymbolAccessibleWithin(
            (field.AssociatedSymbol as IPropertySymbol)?.GetMethod ?? (ISymbol)field,
            root
        );

    /// <summary>一引数の実装の判定
    /// 他の overload は導出の妨げの対象外</summary>
    internal static bool Implements(INamedTypeSymbol type, string name, ITypeSymbol argument) =>
        type.GetMembers(name)
            .OfType<IMethodSymbol>()
            .Any(method =>
                method is { Arity: 0, Parameters.Length: 1 }
                && SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, argument)
            );
}
