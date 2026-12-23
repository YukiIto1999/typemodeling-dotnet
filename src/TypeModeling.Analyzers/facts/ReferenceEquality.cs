using System.Linq;
using Microsoft.CodeAnalysis;

namespace TypeModeling.Analyzers.Facts;

/// <summary>Equals が参照で比べる型の判定</summary>
public static class ReferenceEquality
{
    /// <summary>Equals が参照で比べる型かの判定</summary>
    /// <param name="type">field の型</param>
    /// <returns>配列か System.Object の Equals を上書きせず IEquatable&lt;自身&gt; も実装しない値を持ちうる class のときの true</returns>
    /// <remarks>
    /// object・string・delegate・record・型引数・interface・struct は報告の対象外
    /// 理由: 値での比較か比べ方の不明
    /// Never のような値を持たない class の member は報告の対象外
    /// 理由: null しか持てず参照で比べても同じ内容の値が等しくなる member
    /// </remarks>
    public static bool ComparesByReference(ITypeSymbol type) =>
        type switch
        {
            IArrayTypeSymbol => true,
            INamedTypeSymbol
            {
                TypeKind: TypeKind.Class,
                IsRecord: false,
                SpecialType: SpecialType.None
            } named => !OverridesEquals(named)
                && !IsEquatableToItself(named)
                && !Uninhabited.Is(named),
            _ => false,
        };

    /// <summary>System.Object より下の型が Equals(object) を上書きするかの判定</summary>
    /// <param name="type">判定対象の class</param>
    /// <returns>自身か System.Object より下の基底型が Equals(object) を上書きするなら true</returns>
    private static bool OverridesEquals(INamedTypeSymbol type)
    {
        for (
            var current = type;
            current is not null && current.SpecialType != SpecialType.System_Object;
            current = current.BaseType
        )
        {
            if (
                current
                    .GetMembers("Equals")
                    .OfType<IMethodSymbol>()
                    .Any(method =>
                        method is { IsOverride: true, Parameters.Length: 1 }
                        && method.Parameters[0].Type.SpecialType == SpecialType.System_Object
                    )
            )
                return true;
        }

        return false;
    }

    /// <summary>IEquatable&lt;自身&gt; を実装するかの判定</summary>
    /// <param name="type">判定対象の class</param>
    /// <returns>IEquatable&lt;自身&gt; を実装するなら true</returns>
    private static bool IsEquatableToItself(INamedTypeSymbol type) =>
        type.AllInterfaces.Any(contract =>
            contract
                is {
                    Name: "IEquatable",
                    IsGenericType: true,
                    ContainingNamespace:
                    { Name: "System", ContainingNamespace.IsGlobalNamespace: true }
                }
            && SymbolEqualityComparer.Default.Equals(contract.TypeArguments[0], type)
        );
}
