using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>公式の機能の宣言に書き換えた後も partial が要るかの判定</summary>
internal static class RemainingParts
{
    /// <summary>書き換えた後の宣言に partial を残すかの判定</summary>
    /// <param name="type">書き換える型</param>
    /// <param name="declaration">型の書き換える宣言</param>
    /// <param name="removed">書き換えが消す member</param>
    /// <param name="vanishes">書き換えの後に生成されなくなる構文木かの判定</param>
    /// <returns>他の宣言か partial の member が残るときの true</returns>
    internal static bool NeedPartial(
        INamedTypeSymbol type,
        TypeDeclarationSyntax declaration,
        IReadOnlyCollection<SyntaxNode> removed,
        Func<SyntaxTree, bool> vanishes
    ) =>
        type.DeclaringSyntaxReferences.Any(reference =>
            (reference.SyntaxTree != declaration.SyntaxTree || reference.Span != declaration.Span)
            && !vanishes(reference.SyntaxTree)
        )
        || declaration.Members.Any(member =>
            member is not BaseTypeDeclarationSyntax
            && member.Modifiers.Any(SyntaxKind.PartialKeyword)
            && !removed.Contains(member)
        );
}
