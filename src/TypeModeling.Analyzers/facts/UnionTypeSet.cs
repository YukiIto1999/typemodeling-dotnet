using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace TypeModeling.Analyzers.Facts;

/// <summary>C# 15 の union 型の判定規則</summary>
/// <remarks>
/// C# 15 と同じ union 型: UnionAttribute を持つ class と struct
/// case 型: union 構築子の引数の型
/// C# 15 の union 宣言での UnionAttribute の metadata だけへの出力
/// source の symbol での Value と構築子の暗黙の宣言
/// </remarks>
public static class UnionTypeSet
{
    /// <summary>union 型を示す属性の metadata 名</summary>
    public const string UnionAttributeMetadataName =
        "System.Runtime.CompilerServices.UnionAttribute";

    /// <summary>compiler や generator が作った member を示す属性の metadata 名</summary>
    internal const string CompilerGeneratedAttributeMetadataName =
        "System.Runtime.CompilerServices.CompilerGeneratedAttribute";

    /// <summary>union の内容を参照する property の名前</summary>
    public const string ValuePropertyName = "Value";

    /// <summary>union 構築子の代わりを提供する入れ子の interface の名前</summary>
    internal const string MemberProviderName = "IUnionMembers";

    /// <summary>union member provider の union 構築子の名前</summary>
    private const string FactoryMethodName = "Create";

    /// <summary>union 型の判定</summary>
    /// <param name="type">判定対象の型</param>
    /// <returns>UnionAttribute を持つ class か struct なら true</returns>
    public static bool IsUnion(ITypeSymbol? type) =>
        type is INamedTypeSymbol { TypeKind: TypeKind.Struct or TypeKind.Class } named
        && (
            named
                .OriginalDefinition.GetAttributes()
                .Any(attribute =>
                    attribute.AttributeClass?.ToDisplayString() == UnionAttributeMetadataName
                ) || IsLanguageUnion(named)
        );

    /// <summary>C# 15 の union 宣言での compiler による暗黙の Value</summary>
    internal static bool IsLanguageUnion(INamedTypeSymbol type) =>
        type
            .OriginalDefinition.GetMembers(ValuePropertyName)
            .Any(member => member is IPropertySymbol { IsImplicitlyDeclared: true });

    /// <summary>case 型を並べる宣言(C# 15 の union 宣言と [Union] の宣言の形)から作った union 型かの判定</summary>
    /// <param name="union">union 型</param>
    /// <returns>union 構築子が全て compiler か generator の作ったものなら true</returns>
    /// <remarks>generator による構築子への CompilerGenerated の付与
    /// 別の assembly の宣言でも見分けるための印</remarks>
    internal static bool IsDeclaredUnion(INamedTypeSymbol union)
    {
        var constructors = union.InstanceConstructors.Where(IsCreationMember).ToArray();
        return constructors.Length > 0
            && constructors.All(constructor =>
                constructor.IsImplicitlyDeclared
                || constructor
                    .GetAttributes()
                    .Any(attribute =>
                        attribute.AttributeClass?.ToDisplayString()
                        == CompilerGeneratedAttributeMetadataName
                    )
            );
    }

    /// <summary>Value が null を取りうるかの判定</summary>
    /// <param name="union">union 型</param>
    /// <returns>null を取りうる case 型を持つなら true</returns>
    internal static bool HasNullableCase(INamedTypeSymbol union) => CaseTypes(union).Any(CanBeNull);

    /// <summary>default の値(Value が null)が case に当たるかの判定</summary>
    /// <param name="union">union 型</param>
    /// <returns>null を取ると宣言した case 型を持つなら true</returns>
    /// <remarks>
    /// nullable の注釈の無い文脈の参照型の null を取ると宣言していない扱い
    /// 理由: C# 7.3 の全ての参照型の注釈の欠如
    /// それを数えたときの 7.3 の union の default の禁止の不可
    /// </remarks>
    internal static bool HasDeclaredNullableCase(INamedTypeSymbol union) =>
        CaseTypes(union)
            .Any(type =>
                type is { IsReferenceType: true } and not ITypeParameterSymbol
                    ? type.NullableAnnotation == NullableAnnotation.Annotated
                    : CanBeNull(type)
            );

    /// <summary>case 型の値が null になりうるかの判定</summary>
    /// <param name="type">case 型</param>
    /// <returns>null を取りうる場合に true
    /// nullable の注釈の無い文脈の参照型も null を取る型</returns>
    /// <remarks>struct と unmanaged の制約を持つ型引数の値型としての最初の分岐での扱い</remarks>
    internal static bool CanBeNull(ITypeSymbol type) =>
        type switch
        {
            { IsValueType: true } => type.OriginalDefinition.SpecialType
                == SpecialType.System_Nullable_T,
            ITypeParameterSymbol parameter => !parameter.HasNotNullConstraint,
            _ => type.NullableAnnotation != NullableAnnotation.NotAnnotated,
        };

    /// <summary>union 型の case 型</summary>
    /// <param name="union">union 型</param>
    /// <returns>union 構築子の引数の型</returns>
    public static ImmutableArray<ITypeSymbol> CaseTypes(INamedTypeSymbol union)
    {
        if (MemberProvider(union) is { } provider)
        {
            return
            [
                .. provider
                    .GetMembers(FactoryMethodName)
                    .OfType<IMethodSymbol>()
                    .Where(method =>
                        method.IsStatic
                        && IsCreationMember(method)
                        && SymbolEqualityComparer.Default.Equals(method.ReturnType, union)
                    )
                    .Select(method => method.Parameters[0].Type),
            ];
        }

        return
        [
            .. union
                .InstanceConstructors.Where(IsCreationMember)
                .Select(constructor => constructor.Parameters[0].Type),
        ];
    }

    /// <summary>union の内容を参照する property</summary>
    /// <param name="union">union 型</param>
    /// <returns>object 型で公開の get を持つ Value
    /// なければ null</returns>
    internal static IPropertySymbol? ValueProperty(INamedTypeSymbol union)
    {
        var definingType = (ITypeSymbol?)MemberProvider(union) ?? union;
        var members = definingType.GetMembers(ValuePropertyName);
        return
            members.Length == 1
            && members[0]
                is IPropertySymbol
                {
                    IsStatic: false,
                    Type.SpecialType: SpecialType.System_Object,
                    GetMethod.DeclaredAccessibility: Accessibility.Public,
                } property
            ? property
            : null;
    }

    /// <summary>union 型が直接含み実装する union member provider</summary>
    /// <param name="union">union 型</param>
    /// <returns>union member provider の interface
    /// なければ null</returns>
    internal static INamedTypeSymbol? MemberProvider(INamedTypeSymbol union) =>
        union
            .GetTypeMembers(MemberProviderName)
            .FirstOrDefault(nested =>
                nested.TypeKind == TypeKind.Interface
                && union.AllInterfaces.Contains(nested, SymbolEqualityComparer.Default)
            );

    /// <summary>union 構築子の判定</summary>
    /// <param name="method">判定対象の構築子か factory method</param>
    /// <returns>公開で値渡しか in の引数を一つだけ持つときの true</returns>
    private static bool IsCreationMember(IMethodSymbol method) =>
        method.DeclaredAccessibility == Accessibility.Public
        && method.Parameters.Length == 1
        && method.Parameters[0].RefKind is RefKind.None or RefKind.In;
}
