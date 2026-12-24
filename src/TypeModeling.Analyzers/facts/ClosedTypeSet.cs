using System;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace TypeModeling.Analyzers.Facts;

/// <summary>閉じた型の判定規則</summary>
/// <remarks>
/// 閉じた型: TypeModeling の Closed 属性を持つ class と enum と C# 15 の closed で宣言した class
/// closed を理解する Roslyn での compiler が付ける IsClosedType 属性の属性の一覧からの除外と ITypeSymbol.IsClosed での表示
/// それより前の Roslyn での metadata の IsClosedType 属性のそのままの一覧への表示
/// </remarks>
public static class ClosedTypeSet
{
    /// <summary>TypeModeling の Closed 属性の metadata 名</summary>
    public const string ClosedAttributeMetadataName = "TypeModeling.Domain.ClosedAttribute";

    /// <summary>C# 15 の compiler が closed の class に付ける属性の metadata 名</summary>
    internal const string IsClosedTypeAttributeMetadataName =
        "System.Runtime.CompilerServices.IsClosedTypeAttribute";

    /// <summary>実行中の Roslyn の ITypeSymbol.IsClosed の getter
    /// closed を理解しない Roslyn では null</summary>
    private static readonly Func<ITypeSymbol, bool>? LanguageClosedGetter = typeof(ITypeSymbol)
        .GetProperty("IsClosed")
        ?.GetGetMethod()
        is { } getter
        ? (Func<ITypeSymbol, bool>)Delegate.CreateDelegate(typeof(Func<ITypeSymbol, bool>), getter)
        : null;

    /// <summary>閉じた class の判定</summary>
    /// <param name="type">判定対象の型</param>
    /// <returns>Closed 属性か closed の宣言で閉じた class なら true</returns>
    internal static bool IsClosedClass(ITypeSymbol? type) =>
        type is INamedTypeSymbol { TypeKind: TypeKind.Class } named
        && IsClosedDefinition(named.OriginalDefinition);

    /// <summary>TypeModeling の Closed 属性で閉じた class の判定</summary>
    /// <param name="type">判定対象の型</param>
    /// <returns>Closed 属性を持つ class なら true</returns>
    /// <remarks>TypeModeling の検査は属性の形だけ
    /// 理由: closed で宣言した class の宣言と派生の規則の compiler による検査</remarks>
    internal static bool IsClosedByAttribute(ITypeSymbol? type) =>
        type is INamedTypeSymbol { TypeKind: TypeKind.Class } named
        && HasAttribute(named.OriginalDefinition, ClosedAttributeMetadataName);

    /// <summary>閉じた enum の判定</summary>
    /// <param name="type">判定対象の型</param>
    /// <returns>閉じた enum なら true</returns>
    internal static bool IsClosedEnum(ITypeSymbol? type) =>
        type is INamedTypeSymbol { TypeKind: TypeKind.Enum } named
        && HasAttribute(named.OriginalDefinition, ClosedAttributeMetadataName);

    /// <summary>網羅の判定で閉じた型として扱う型</summary>
    /// <param name="type">pattern が受け取る型
    /// 型のない式なら null</param>
    /// <returns>閉じた型そのもの・閉じた class に制約された型引数ならその class・それ以外は null</returns>
    /// <remarks>
    /// C# 15 の「Exhaustiveness of type parameters constrained to closed type」への準拠
    /// 型引数が複数の閉じた class に制約されるときの最初に見つかった制約の採用
    /// 理由: それらの一つの派生の連鎖への並びと外側の class に足す pattern での内側の class の派生の扱い
    /// </remarks>
    public static INamedTypeSymbol? EffectiveClosedType(ITypeSymbol? type)
    {
        if (type is not ITypeParameterSymbol parameter)
            return type is INamedTypeSymbol named && IsClosedDefinition(named.OriginalDefinition)
                ? named
                : null;

        foreach (var constraint in parameter.ConstraintTypes)
        {
            if (EffectiveClosedType(constraint) is { } closed)
                return closed;
        }

        return null;
    }

    /// <summary>元定義が閉じた型かの判定</summary>
    /// <param name="definition">判定対象の元定義</param>
    /// <returns>Closed 属性を持つか closed で宣言した class なら true</returns>
    private static bool IsClosedDefinition(INamedTypeSymbol definition) =>
        HasAttribute(definition, ClosedAttributeMetadataName) || IsLanguageClosed(definition);

    /// <summary>C# 15 の closed で宣言した class かの判定</summary>
    /// <param name="definition">判定対象の元定義</param>
    /// <returns>closed で宣言した class なら true</returns>
    private static bool IsLanguageClosed(INamedTypeSymbol definition) =>
        definition.TypeKind == TypeKind.Class
        && (
            LanguageClosedGetter is { } getter
                ? getter(definition)
                : HasAttribute(definition, IsClosedTypeAttributeMetadataName)
        );

    /// <summary>属性を持つかの判定</summary>
    /// <param name="definition">判定対象の元定義</param>
    /// <param name="metadataName">属性の metadata 名</param>
    /// <returns>属性を持つなら true</returns>
    internal static bool HasAttribute(INamedTypeSymbol definition, string metadataName) =>
        definition
            .GetAttributes()
            .Any(attribute => attribute.AttributeClass?.ToDisplayString() == metadataName);
}
