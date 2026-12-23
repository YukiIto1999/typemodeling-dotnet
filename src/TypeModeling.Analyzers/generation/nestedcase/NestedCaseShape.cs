using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Generation.NestedCase;

/// <summary>閉じた型の直下の partial の宣言を case にできるかの分類</summary>
/// <remarks>
/// F# の union が case を型の宣言の中に並べる形に当たる case の宣言
/// 閉じた class の直下の partial の class と record
/// 基底型を書かない宣言への generator による sealed と閉じた型への基底の補い
/// static の class と interface の case の宣言からの除外
/// 理由: 値を持たない型
/// </remarks>
internal static class NestedCaseShape
{
    /// <summary>入れ子の型の分類</summary>
    /// <param name="nested">閉じた型の直下に入れ子で宣言した型</param>
    /// <returns>case の宣言としての分類</returns>
    internal static NestedCaseKind Classify(INamedTypeSymbol nested)
    {
        if (
            nested.ContainingType is not { } closed
            || !ClosedTypeSet.IsClosedClass(closed)
            || !IsCaseDeclaration(nested)
        )
            return NestedCaseKind.NotCase;

        if (DerivesFrom(nested, closed))
            return NestedCaseKind.Declared;

        return Obstacle(nested, closed) is null
            ? NestedCaseKind.Completable
            : NestedCaseKind.NotCompletable;
    }

    /// <summary>generator が sealed と基底型を補えない理由</summary>
    /// <param name="nested">閉じた型の直下の partial の宣言</param>
    /// <param name="closed">外側の閉じた型</param>
    /// <returns>補えない理由と直し方の文
    /// 補えるなら null</returns>
    internal static string? Obstacle(INamedTypeSymbol nested, INamedTypeSymbol closed)
    {
        var kind = closed.IsRecord ? "record" : "class";
        if (nested.TypeKind == TypeKind.Struct)
            return $"struct は閉じた型を基底型にできないので、{kind} で宣言する。";

        if (nested.IsRecord != closed.IsRecord)
            return $"閉じた型が {kind} なので、case も {kind} で宣言する。";

        if (nested.BaseType is { SpecialType: not SpecialType.System_Object } other)
            return $"基底型 '{other.ToDisplayString()}' を持つので、閉じた型を基底型にできない。基底型を外すか、partial を外す。";

        if (nested.IsAbstract)
            return "abstract の宣言には sealed を補えないので、閉じた型を基底型に明示する。";

        if (!PartialDeclaration.AllContainersArePartial(nested))
            return "外側の型が partial でないので、generator が宣言を足せない。外側の型を全て partial にする。";

        return null;
    }

    /// <summary>case の宣言に当たる構文かの判定</summary>
    /// <param name="node">判定する構文</param>
    /// <returns>class・record・struct の型の宣言の直下の static でない partial の class・record・struct の宣言なら true</returns>
    /// <remarks>閉じた型かの意味の解析での確認</remarks>
    internal static bool IsCandidateSyntax(SyntaxNode node) =>
        node is ClassDeclarationSyntax or StructDeclarationSyntax or RecordDeclarationSyntax
        && node.Parent is ClassDeclarationSyntax or RecordDeclarationSyntax
        && ((TypeDeclarationSyntax)node).Modifiers.Any(SyntaxKind.PartialKeyword)
        && !((TypeDeclarationSyntax)node).Modifiers.Any(SyntaxKind.StaticKeyword);

    /// <summary>閉じた型の階層の下に宣言済みかの判定</summary>
    /// <param name="nested">入れ子の型</param>
    /// <param name="closed">外側の閉じた型</param>
    /// <returns>基底型の連鎖に閉じた型の定義があれば true
    /// 型引数の違いの不問</returns>
    private static bool DerivesFrom(INamedTypeSymbol nested, INamedTypeSymbol closed)
    {
        for (var baseType = nested.BaseType; baseType is not null; baseType = baseType.BaseType)
        {
            if (
                SymbolEqualityComparer.Default.Equals(
                    baseType.OriginalDefinition,
                    closed.OriginalDefinition
                )
            )
                return true;
        }

        return false;
    }

    /// <summary>case の宣言に当たる型かの判定</summary>
    /// <param name="nested">入れ子の型</param>
    /// <returns>static でない partial の class・record・struct なら true</returns>
    private static bool IsCaseDeclaration(INamedTypeSymbol nested) =>
        nested.TypeKind is TypeKind.Class or TypeKind.Struct
        && !nested.IsStatic
        && nested
            .DeclaringSyntaxReferences.Select(reference => reference.GetSyntax())
            .OfType<TypeDeclarationSyntax>()
            .Any(syntax => syntax.Modifiers.Any(SyntaxKind.PartialKeyword));
}

/// <summary>閉じた型の直下の宣言の case としての分類</summary>
internal enum NestedCaseKind
{
    /// <summary>case の宣言でない宣言
    /// 閉じた型の直下でないか partial でないか static の class か interface</summary>
    NotCase,

    /// <summary>閉じた型の階層を基底型に宣言済み</summary>
    Declared,

    /// <summary>generator が sealed と閉じた型への基底を補う宣言</summary>
    Completable,

    /// <summary>generator が sealed と基底型を補えない case の宣言</summary>
    NotCompletable,
}
