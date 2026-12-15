using Microsoft.CodeAnalysis;

namespace TypeModeling.Analyzers.Facts;

/// <summary>ValueObject の generator が出力する member の署名と、その署名を生成物として認める規則</summary>
/// <remarks>analyzer が見る最終の compilation では、generator の出力と、手書きや別の generator が足した宣言を source の出どころで区別できない。区別の根拠は署名だけであり、同じ署名の member は同じ型に二つ宣言できず compile error になるので、署名に当たる宣言を認めても同じ経路をもう一つ足す宣言は残らない</remarks>
internal static class ValueObjectContract
{
    /// <summary>ValueObject 属性の metadata 名</summary>
    internal const string AttributeMetadataName = "TypeModeling.Domain.ValueObjectAttribute`1";

    /// <summary>Result 型の metadata 名</summary>
    internal const string ResultMetadataName = "TypeModeling.Domain.Result`2";

    /// <summary>生成する検証済みの基底値を公開する property の名前</summary>
    internal const string ValueName = "Value";

    /// <summary>型に付いた ValueObject 属性の適用と、その属性が指す基底型の取得</summary>
    /// <param name="type">属性を探す型</param>
    /// <param name="attribute">ValueObject 属性の定義</param>
    /// <returns>ValueObject 属性を持たない型では null の、属性の適用と基底型</returns>
    internal static (AttributeData Application, ITypeSymbol Underlying)? Marker(
        INamedTypeSymbol type,
        INamedTypeSymbol attribute
    )
    {
        foreach (var data in type.GetAttributes())
        {
            if (
                data.AttributeClass is { TypeArguments.Length: 1 } candidate
                && SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, attribute)
            )
            {
                return (data, candidate.TypeArguments[0]);
            }
        }

        return null;
    }

    /// <summary>generator が出力する private コンストラクタと同じ署名かの判定</summary>
    /// <param name="constructor">判定対象の instance コンストラクタ</param>
    /// <param name="underlying">値オブジェクトの基底型</param>
    /// <returns>基底型を値で受け取る private コンストラクタの場合に true</returns>
    internal static bool IsGeneratedConstructor(
        IMethodSymbol constructor,
        ITypeSymbol underlying
    ) =>
        constructor
            is {
                MethodKind: MethodKind.Constructor,
                IsStatic: false,
                DeclaredAccessibility: Accessibility.Private,
                Parameters.Length: 1,
            }
        && constructor.Parameters[0].RefKind == RefKind.None
        && SymbolEqualityComparer.Default.Equals(constructor.Parameters[0].Type, underlying);
}
