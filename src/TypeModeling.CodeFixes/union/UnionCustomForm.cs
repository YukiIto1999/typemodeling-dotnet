using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Simplification;

namespace TypeModeling.CodeFixes.Union;

/// <summary>partial コンストラクタの case を持つ型の利用者が member を書く union の型への書き換え</summary>
/// <remarks>
/// 同じ型の partial void Case の宣言の公開のコンストラクタへの同時の書き換え
/// 理由: 生成の止まった型での Case の case 型の喪失
/// </remarks>
internal static class UnionCustomForm
{
    /// <summary>C# 15 の言語の版の値</summary>
    private const int CSharp15 = 1500;

    /// <summary>union の型が実装する interface</summary>
    private const string UnionInterface = "global::System.Runtime.CompilerServices.IUnion";

    /// <summary>型全体の利用者が member を書く union の型への書き換え</summary>
    /// <param name="solution">書き換える前の solution</param>
    /// <param name="type">union 型</param>
    /// <param name="constructors">case のコンストラクタの宣言(全ての partial の宣言)</param>
    /// <param name="methods">partial void Case の宣言(全ての partial の宣言)</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>case の宣言を本体のあるコンストラクタにして最初の case のコンストラクタを持つ宣言に Value と IUnion を足した solution</returns>
    internal static async Task<Solution> RewriteAsync(
        Solution solution,
        INamedTypeSymbol type,
        ImmutableArray<ConstructorDeclarationSyntax> constructors,
        ImmutableArray<MethodDeclarationSyntax> methods,
        CancellationToken cancellationToken
    )
    {
        var primary = constructors[0].Parent!;
        var migrated = solution;
        foreach (
            var inTree in constructors
                .Concat<MemberDeclarationSyntax>(methods)
                .GroupBy(member => member.SyntaxTree)
        )
        {
            if (
                solution.GetDocument(inTree.Key) is not { } document
                || document is SourceGeneratedDocument
            )
                continue;

            var model = (
                await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false)
            )!;
            var root = await inTree.Key.GetRootAsync(cancellationToken).ConfigureAwait(false);
            var conversions =
                ((CSharpParseOptions)inTree.Key.Options).LanguageVersion
                < (LanguageVersion)CSharp15;
            var cases = new HashSet<MemberDeclarationSyntax>(inTree);
            var rewritten = root.ReplaceNodes(
                cases.Select(constructor => constructor.Parent!).Distinct(),
                (original, _) =>
                    Rewrite(
                        (TypeDeclarationSyntax)original,
                        original == primary,
                        cases,
                        type,
                        model,
                        conversions,
                        cancellationToken
                    )
            );
            var simplified = await Simplifier
                .ReduceAsync(
                    document.WithSyntaxRoot(rewritten),
                    Simplifier.Annotation,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);
            migrated = migrated.WithDocumentSyntaxRoot(
                document.Id,
                (await simplified.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false))!
            );
        }

        return migrated;
    }

    /// <summary>一つの partial の宣言の書き換え</summary>
    /// <param name="declaration">case の宣言を持つ宣言</param>
    /// <param name="primary">Value と IUnion を足す宣言か</param>
    /// <param name="cases">書き換える case のコンストラクタと partial void Case の宣言</param>
    /// <param name="type">union 型</param>
    /// <param name="model">宣言の文書の semantic model</param>
    /// <param name="conversions">case 型からの暗黙の変換を書くか(C# 15 より前の版)</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>case のコンストラクタを書き換えて primary のときに Value と IUnion を足した宣言</returns>
    private static TypeDeclarationSyntax Rewrite(
        TypeDeclarationSyntax declaration,
        bool primary,
        HashSet<MemberDeclarationSyntax> cases,
        INamedTypeSymbol type,
        SemanticModel model,
        bool conversions,
        CancellationToken cancellationToken
    )
    {
        var last = declaration.Members.Last(cases.Contains);
        var members = new List<MemberDeclarationSyntax>();
        foreach (var member in declaration.Members)
        {
            if (!cases.Contains(member))
            {
                members.Add(member);
                continue;
            }

            members.AddRange(
                UnionCustomMembers.CaseMembers(
                    member,
                    declaration,
                    type,
                    model,
                    conversions,
                    cancellationToken
                )
            );
            if (primary && member == last)
                members.Add(UnionCustomMembers.ValueProperty(member, model));
        }

        var result = declaration.WithMembers(SyntaxFactory.List(members));
        return primary ? WithUnionInterface(result) : result;
    }

    /// <summary>基底の並びに IUnion を足した宣言</summary>
    /// <param name="declaration">union 型の宣言</param>
    /// <returns>IUnion を基底の並びの最後に足した宣言</returns>
    private static TypeDeclarationSyntax WithUnionInterface(TypeDeclarationSyntax declaration)
    {
        var union = SyntaxFactory.SimpleBaseType(
            SyntaxFactory
                .ParseTypeName(UnionInterface)
                .WithAdditionalAnnotations(Simplifier.Annotation)
        );
        if (declaration.BaseList is { Types: var types } baseList)
        {
            var last = types[types.Count - 1];
            return declaration.WithBaseList(
                baseList.WithTypes(
                    SyntaxFactory.SeparatedList(
                        types
                            .Replace(last, last.WithoutTrailingTrivia())
                            .Add(union.WithTrailingTrivia(last.GetTrailingTrivia())),
                        types
                            .GetSeparators()
                            .Append(
                                SyntaxFactory
                                    .Token(SyntaxKind.CommaToken)
                                    .WithTrailingTrivia(SyntaxFactory.Space)
                            )
                    )
                )
            );
        }

        var name = declaration.TypeParameterList?.GreaterThanToken ?? declaration.Identifier;
        return declaration
            .ReplaceToken(name, name.WithTrailingTrivia(SyntaxFactory.Space))
            .WithBaseList(
                SyntaxFactory.BaseList(
                    SyntaxFactory
                        .Token(SyntaxKind.ColonToken)
                        .WithTrailingTrivia(SyntaxFactory.Space),
                    SyntaxFactory.SingletonSeparatedList<BaseTypeSyntax>(
                        union.WithTrailingTrivia(name.TrailingTrivia)
                    )
                )
            );
    }
}
