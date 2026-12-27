using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;
using TypeModeling.CodeFixes.Migration;

namespace TypeModeling.CodeFixes.Union;

/// <summary>生成した HasValue と TryGetValue の利用の書き換え</summary>
/// <param name="Changes">利用を照合にする文書ごとの text の変更</param>
/// <param name="Kept">照合に書けない利用のために宣言に残す member</param>
internal sealed record UnionReadPlan(
    Dictionary<DocumentId, List<TextChange>> Changes,
    ImmutableArray<ISymbol> Kept
);

/// <summary>値型の case を持つ union に生成した HasValue と TryGetValue の利用の C# 15 の照合への書き換え</summary>
/// <remarks>
/// <c>pet.HasValue</c> の <c>pet is not null</c> への書き換え
/// <c>pet.TryGetValue(out int n)</c> の <c>pet is int n</c> への書き換え
/// 否定の <c>is null</c> と <c>is not int n</c> への書き換え
/// </remarks>
internal static class UnionValueReads
{
    /// <summary>union に生成する値の有無の property の名前</summary>
    private const string HasValue = "HasValue";

    /// <summary>union に生成する case の値の取り出しの method の名前</summary>
    private const string TryGetValue = "TryGetValue";

    /// <summary>union 宣言が持たない生成した member の利用の書き換え</summary>
    /// <param name="solution">書き換える前の solution</param>
    /// <param name="union">書き換える union</param>
    /// <param name="rewrites">利用を照合に書き換えるか
    /// 利用のある member を全て残すときの false</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>利用の書き換えと宣言に残す member</returns>
    internal static async Task<UnionReadPlan> PlanAsync(
        Solution solution,
        INamedTypeSymbol union,
        bool rewrites,
        CancellationToken cancellationToken
    )
    {
        var changes = new Dictionary<DocumentId, List<TextChange>>();
        var kept = ImmutableArray.CreateBuilder<ISymbol>();
        var generated = union
            .GetMembers(HasValue)
            .Concat(union.GetMembers(TryGetValue))
            .Where(member =>
                member.DeclaringSyntaxReferences.All(reference =>
                    MigrationSyntax.UserDocument(solution, reference.SyntaxTree) is null
                )
            );
        foreach (var member in generated)
        {
            var reads = await ReadsAsync(solution, member, cancellationToken).ConfigureAwait(false);
            if (reads.Exists(read => !rewrites || read.Matching is null))
            {
                kept.Add(member);
                continue;
            }

            foreach (var (document, matching) in reads)
            {
                if (!changes.TryGetValue(document, out var edits))
                    changes[document] = edits = [];
                edits.AddRange(matching!);
            }
        }

        return new UnionReadPlan(changes, kept.ToImmutable());
    }

    /// <summary>生成した member の利用者の文書での利用</summary>
    /// <param name="solution">solution</param>
    /// <param name="member">生成した member</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>利用の文書と照合への変更
    /// 照合に書けない利用の変更の null</returns>
    private static async Task<
        List<(DocumentId Document, IEnumerable<TextChange>? Matching)>
    > ReadsAsync(Solution solution, ISymbol member, CancellationToken cancellationToken)
    {
        var references = await SymbolFinder
            .FindReferencesAsync(member, solution, cancellationToken)
            .ConfigureAwait(false);
        var reads = new List<(DocumentId, IEnumerable<TextChange>?)>();
        foreach (
            var location in references
                .SelectMany(reference => reference.Locations)
                .Select(found => found.Location)
                .Distinct()
        )
        {
            if (MigrationSyntax.UserDocument(solution, location.SourceTree) is not { } document)
                continue;

            var root = (
                await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false)
            )!;
            var model = (
                await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false)
            )!;
            reads.Add(
                (
                    document.Id,
                    root.FindToken(location.SourceSpan.Start, findInsideTrivia: true).Parent
                        is IdentifierNameSyntax name
                        ? Matching(name, model, cancellationToken)
                        : null
                )
            );
        }

        return reads;
    }

    /// <summary>一つの利用の照合への変更</summary>
    /// <param name="name">利用の member の名前</param>
    /// <param name="model">利用の文書の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>text の変更
    /// 照合に書けないときの null</returns>
    private static IEnumerable<TextChange>? Matching(
        IdentifierNameSyntax name,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        ExpressionSyntax read =
            name.Parent
                is MemberAccessExpressionSyntax
                {
                    RawKind: (int)SyntaxKind.SimpleMemberAccessExpression
                } access
            && access.Name == name
                ? access
                : name;
        if (read.Parent is BaseExpressionColonSyntax || StartsWithBinding(read))
            return null;

        var head = read == name ? "this is " : " is ";
        if (read.Parent is InvocationExpressionSyntax call && call.Expression == read)
        {
            return CaseType(call, model, cancellationToken) is var (type, designation)
                ? UnionReadPattern.Changes(call, name, head, type, designation)
                : null;
        }

        return
            name.Identifier.ValueText == HasValue
            && name.Parent is not CrefSyntax
            && model.GetOperation(read, cancellationToken)
                is IPropertyReferenceOperation { Parent: not INameOfOperation }
            ? UnionReadPattern.Changes(read, name, head, "null", string.Empty)
            : null;
    }

    /// <summary>利用が条件付きアクセスの ?. か ?[] で始まるかの判定</summary>
    /// <param name="read">利用の式</param>
    /// <returns>条件付きアクセスの後の部分の始まりなら true
    /// 理由: 条件付きアクセスの途中に置けない is の式</returns>
    private static bool StartsWithBinding(ExpressionSyntax read) =>
        read.Parent is MemberBindingExpressionSyntax
        || read.Ancestors()
            .OfType<ConditionalAccessExpressionSyntax>()
            .Any(conditional => conditional.WhenNotNull.SpanStart == read.SpanStart);

    /// <summary>TryGetValue の呼び出しが取り出す型と変数</summary>
    /// <param name="call">呼び出し</param>
    /// <param name="model">呼び出しの semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>型の pattern の型の text と空白で始まる変数の名前
    /// 引数で変数を宣言しない呼び出し・文の呼び出し・型の pattern に書けない型のときの null</returns>
    private static (string Type, string Designation)? CaseType(
        InvocationExpressionSyntax call,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        if (
            call.Parent is ExpressionStatementSyntax
            || call.ArgumentList.Arguments is not { Count: 1 } arguments
            || model.GetSymbolInfo(call, cancellationToken).Symbol
                is not IMethodSymbol { Parameters: { Length: 1 } parameters }
            || parameters[0].Type is { IsTupleType: true } or { TypeKind: TypeKind.Dynamic }
        )
            return null;

        var designation = arguments[0].Expression switch
        {
            DeclarationExpressionSyntax { Designation: SingleVariableDesignationSyntax variable } =>
                " " + variable.Identifier.Text,
            DeclarationExpressionSyntax { Designation: DiscardDesignationSyntax } => string.Empty,
            IdentifierNameSyntax { Identifier.ValueText: "_" } discard
                when model.GetSymbolInfo(discard, cancellationToken).Symbol
                    is null
                        or IDiscardSymbol => string.Empty,
            _ => null,
        };
        return designation is null
            ? null
            : (
                MigrationSyntax.TypeText(
                    parameters[0].Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated),
                    model,
                    call.SpanStart
                ),
                designation
            );
    }
}
