using System.Linq;
using Microsoft.CodeAnalysis;

namespace TypeModeling.Analyzers.Facts;

/// <summary>Equals が参照で比べる型の判定</summary>
public static class ReferenceEquality
{
    /// <summary>Equals が参照で比べる型かの判定</summary>
    /// <param name="type">field の型</param>
    /// <param name="compilation">解析中の compilation</param>
    /// <returns>配列か System.Object の Equals を上書きせず IEquatable&lt;自身&gt; も実装しない値を持ちうる class のときの true</returns>
    /// <remarks>
    /// object・string・delegate・record・型引数・interface・struct は報告の対象外
    /// 理由: 値での比較か比べ方の不明
    /// Never のような値を持たない class の member は報告の対象外
    /// 理由: null しか持てず参照で比べても同じ内容の値が等しくなる member
    /// 閉じた class の比べ方は値の実行時の型である case での判定
    /// </remarks>
    public static bool ComparesByReference(ITypeSymbol type, Compilation compilation) =>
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
                && !Uninhabited.Is(named)
                && (!ClosedTypeSet.IsClosedClass(named) || HasCaseByReference(named, compilation)),
            _ => false,
        };

    /// <summary>閉じた class が参照で比べる case を持つかの判定</summary>
    /// <param name="closed">Equals(object) を上書きしない閉じた class</param>
    /// <param name="compilation">解析中の compilation</param>
    /// <returns>Equals(object) を上書きしない具象の case が閉じた中間の class の下を含めてあれば true</returns>
    /// <remarks>
    /// 別の assembly の非公開の case が見えないときの対象外
    /// 理由: 比べ方の不明
    /// case の IEquatable&lt;自身&gt; だけの実装は参照の比較
    /// 理由: 基底の型での比較が呼ぶ Equals(object)
    /// </remarks>
    private static bool HasCaseByReference(INamedTypeSymbol closed, Compilation compilation) =>
        ClosedSubtypes.TryGetDirectSubtypeDefinitions(
            closed.OriginalDefinition,
            compilation,
            out var cases
        )
        && cases.Any(nested =>
            !OverridesEquals(nested)
            && !Uninhabited.Is(nested)
            && (!ClosedTypeSet.IsClosedClass(nested) || HasCaseByReference(nested, compilation))
        );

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
