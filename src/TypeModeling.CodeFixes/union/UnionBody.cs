using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Diagnostics.Migration;
using TypeModeling.CodeFixes.Migration;

namespace TypeModeling.CodeFixes.Union;

/// <summary>case 型の並びを置く宣言に足す text</summary>
/// <param name="CaseList">括弧で囲んだ case 型の並び</param>
/// <param name="Members">本体の終わりに足す member
/// 足さないときの空</param>
internal sealed record UnionBody(string CaseList, string Members)
{
    /// <summary>case 型の書き方が宣言の頭で別の型を指すときの nullable の注釈を保つ短い書式</summary>
    private static readonly SymbolDisplayFormat CaseTypeFormat =
        SymbolDisplayFormat.MinimallyQualifiedFormat.AddMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier
        );

    /// <summary>書き換えの対象の宣言に足す text</summary>
    /// <param name="target">書き換えの対象</param>
    /// <param name="kept">宣言に残す生成した member</param>
    /// <param name="models">文書の tree ごとの semantic model</param>
    /// <returns>case 型の並びと member</returns>
    internal static UnionBody Of(
        UnionDeclarationTarget target,
        ImmutableArray<ISymbol> kept,
        IReadOnlyDictionary<SyntaxTree, SemanticModel> models
    ) =>
        new(
            CaseTypes(target.Cases, target.Declaration, models),
            ReadMembers(kept, target, models[target.Declaration.SyntaxTree])
        );

    /// <summary>case 型の並び</summary>
    /// <param name="cases">全ての partial の宣言の Case の宣言(case 型の順)</param>
    /// <param name="declaration">case 型の並びを置く partial の宣言</param>
    /// <param name="models">文書の tree ごとの semantic model</param>
    /// <returns>括弧で囲んだ case 型の並び</returns>
    private static string CaseTypes(
        ImmutableArray<MethodDeclarationSyntax> cases,
        TypeDeclarationSyntax declaration,
        IReadOnlyDictionary<SyntaxTree, SemanticModel> models
    ) =>
        "("
        + string.Join(
            ", ",
            cases.Select(method =>
                CaseType(
                    method,
                    models[method.SyntaxTree],
                    declaration,
                    models[declaration.SyntaxTree]
                )
            )
        )
        + ")";

    /// <summary>宣言の本体の終わりに足す member の text</summary>
    /// <param name="kept">宣言に残す生成した member</param>
    /// <param name="target">書き換えの対象</param>
    /// <param name="model">case 型の並びを置く宣言の文書の semantic model</param>
    /// <returns>空行で区切って Case の宣言と同じ深さに字下げした member の行</returns>
    private static string ReadMembers(
        ImmutableArray<ISymbol> kept,
        UnionDeclarationTarget target,
        SemanticModel model
    )
    {
        var first = target.Cases[0];
        var newLine = MigrationSyntax.EndOfLine(target.Declaration);
        var indent = MigrationSyntax.Indent(first.GetLeadingTrivia());
        var outer = MigrationSyntax.Indent(target.Declaration.GetLeadingTrivia());
        var unit = indent.Length > outer.Length ? indent.Substring(outer.Length) : string.Empty;
        return string.Join(
            newLine,
            kept.Select(member =>
                string.Concat(
                    UnionReadMembers
                        .Lines(member, model, first.SpanStart, unit)
                        .Select(line => (line.Length == 0 ? line : indent + line) + newLine)
                )
            )
        );
    }

    /// <summary>case 型の並びに書く型</summary>
    /// <param name="method">Case の宣言</param>
    /// <param name="methodModel">Case の宣言の文書の semantic model</param>
    /// <param name="declaration">case 型の並びを置く partial の宣言</param>
    /// <param name="model">並びを置く宣言の文書の semantic model</param>
    /// <returns>Case の引数の型の書き方
    /// 並びを置く宣言の頭(型の member が見えない)で別の型を指すときのそこで指せる書き方</returns>
    private static string CaseType(
        MethodDeclarationSyntax method,
        SemanticModel methodModel,
        TypeDeclarationSyntax declaration,
        SemanticModel model
    )
    {
        var syntax = method.ParameterList.Parameters[0].Type!;
        var type = methodModel.GetTypeInfo(syntax).Type;
        var position = declaration.Identifier.SpanStart;
        var bound = model
            .GetSpeculativeTypeInfo(
                position,
                syntax,
                SpeculativeBindingOption.BindAsTypeOrNamespace
            )
            .Type;
        return type is null || SymbolEqualityComparer.Default.Equals(type, bound)
            ? syntax.ToString()
            : type.ToMinimalDisplayString(model, position, CaseTypeFormat);
    }
}
