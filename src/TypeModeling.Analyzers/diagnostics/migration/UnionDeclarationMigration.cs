using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Diagnostics.UnionType;
using TypeModeling.Analyzers.Facts;
using TypeModeling.Analyzers.Generation;
using TypeModeling.Analyzers.Generation.Union;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>union 宣言に書き換えられる [Union] の型</summary>
/// <param name="Declaration">case 型の並びを置く最初の Case の宣言を持つ partial の宣言</param>
/// <param name="Cases">全ての partial の宣言の Case の宣言
/// case 型の順</param>
/// <param name="BoxesValues">union 宣言が box する値型の case を持つかの判定</param>
/// <param name="IsPartial">書き換えの後も partial が要るかの判定</param>
public sealed record UnionDeclarationTarget(
    TypeDeclarationSyntax Declaration,
    ImmutableArray<MethodDeclarationSyntax> Cases,
    bool BoxesValues,
    bool IsPartial
);

/// <summary>C# 15 の union 宣言に書き換えられる [Union] と partial void Case の宣言の形</summary>
/// <remarks>
/// record でも ref でもない struct を作り union 宣言の member の制約(TYPMOD007 から TYPMOD011・TYPMOD014)を持つ union 宣言
/// 扱わない型: TYPMOD304 の書き換えを先に済ませる partial コンストラクタの case を持つ型
/// 扱わない型: 他の generator や道具の出力の宣言を持つ型
/// 理由: union にした宣言と残る partial struct の種類の違い
/// </remarks>
public static class UnionDeclarationMigration
{
    /// <summary>union 宣言に書き換えられる型の書き換えの対象</summary>
    /// <param name="type">判定する型</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>書き換えの対象
    /// 書き換えられないなら null</returns>
    public static UnionDeclarationTarget? Of(
        INamedTypeSymbol type,
        CancellationToken cancellationToken
    )
    {
        if (
            type is not { TypeKind: TypeKind.Struct, IsRecord: false, IsRefLikeType: false }
            || !UnionTypeSet.IsUnion(type)
            || !UnionPartialConstructorFormAnalyzer.CaseConstructors(type).IsEmpty
            || type.DeclaringSyntaxReferences.Any(reference =>
                !PartialDeclaration.IsOutput(reference.SyntaxTree)
                && GeneratedSyntax.IsGenerated(reference.SyntaxTree, cancellationToken)
            )
        )
            return null;

        var cases = UnionDeclarationShape
            .CaseMethods(type)
            .Select(method => method.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken))
            .OfType<MethodDeclarationSyntax>()
            .ToImmutableArray();
        if (
            cases.IsEmpty
            || cases[0].Parent is not TypeDeclarationSyntax declaration
            || cases.Any(method =>
                method.Parent is not TypeDeclarationSyntax || !CSharp15.HasUnions(method.SyntaxTree)
            )
            || UnionDeclarationRules
                .Violations(type, null, cancellationToken)
                .Any(violation =>
                    violation.Location?.SourceTree is not { } tree
                    || !GeneratedSyntax.IsGenerated(tree, cancellationToken)
                )
        )
            return null;

        return new UnionDeclarationTarget(
            declaration,
            cases,
            UnionDeclarationShape.HasValueTypeCase(type),
            RemainingParts.NeedPartial(type, declaration, cases, tree =>
                tree.FilePath.EndsWith(UnionDeclarationShape.SourceSuffix, StringComparison.Ordinal)
            )
        );
    }
}
