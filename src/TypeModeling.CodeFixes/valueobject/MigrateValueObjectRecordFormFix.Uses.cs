using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Facts;
using TypeModeling.CodeFixes.Migration;

namespace TypeModeling.CodeFixes.ValueObject;

/// <summary>利用者の文書の with 式と旧い形の generator の Create の呼び出しの書き換え</summary>
public sealed partial class MigrateValueObjectRecordFormFix
{
    /// <summary>利用者の文書の with 式の書き換えと Create の呼び出しの Parse への書き換えの登録</summary>
    /// <param name="solution">書き換える solution</param>
    /// <param name="type">[ValueObject&lt;T&gt;] の record</param>
    /// <param name="project">record の宣言の project</param>
    /// <param name="plans">文書ごとの書き換えの計画</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>登録の完了</returns>
    private static async Task PlanUsesAsync(
        Solution solution,
        INamedTypeSymbol type,
        ProjectId project,
        Dictionary<DocumentId, DocumentPlan> plans,
        CancellationToken cancellationToken
    )
    {
        foreach (var document in MigrationSyntax.DependentDocuments(solution, project))
        {
            var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
            var copies = root!.DescendantNodes().OfType<WithExpressionSyntax>().ToArray();
            var creates = root.DescendantNodes()
                .OfType<IdentifierNameSyntax>()
                .Where(name => name.Identifier.ValueText == CreateName)
                .ToArray();
            if (copies.Length == 0 && creates.Length == 0)
                continue;

            var model = (
                await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false)
            )!;
            var plan = Plan(plans, document);
            plan.Copies.AddRange(
                copies
                    .Where(copy =>
                        MigrationSyntax.Same(
                            model.GetTypeInfo(copy.Expression, cancellationToken).Type,
                            type
                        )
                    )
                    .Select(copy => copy.Span)
            );
            foreach (
                var create in creates.Where(name =>
                    IsRemovedCreate(name, type, model, cancellationToken)
                )
            )
                plan.Renames[create.Identifier.SpanStart] = ValueObjectContract.ParseName;
        }
    }

    /// <summary>0.6.0 より前の generator が旧い形に生成した自身の型に包む method の名前</summary>
    private const string CreateName = "Create";

    /// <summary>旧い形の generator の Create の呼び出しかの判定</summary>
    /// <param name="name">Create という名前</param>
    /// <param name="type">[ValueObject&lt;T&gt;] の record</param>
    /// <param name="model">名前の文書の semantic model</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>解決できない名前で型の名前で修飾されるか修飾が無く型の中にあるときの true</returns>
    private static bool IsRemovedCreate(
        IdentifierNameSyntax name,
        INamedTypeSymbol type,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        if (
            model.GetSymbolInfo(name, cancellationToken)
            is not { Symbol: null, CandidateSymbols.IsEmpty: true }
        )
            return false;

        if (name.Parent is MemberAccessExpressionSyntax access && access.Name == name)
            return MigrationSyntax.Same(
                model.GetSymbolInfo(access.Expression, cancellationToken).Symbol as ITypeSymbol,
                type
            );

        if (
            name.Parent
            is MemberAccessExpressionSyntax
                or QualifiedNameSyntax
                or MemberBindingExpressionSyntax
        )
            return false;

        for (
            var container = model
                .GetEnclosingSymbol(name.SpanStart, cancellationToken)
                ?.ContainingType;
            container is not null;
            container = container.ContainingType
        )
        {
            if (MigrationSyntax.Same(container, type))
                return true;
        }

        return false;
    }
}
