using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TypeModeling.CodeFixes.Derivation;

/// <summary><see cref="AddSequenceEqualityFix"/> の型 symbol ごとに一組を書く FixAll</summary>
/// <remarks>
/// 文書と project をまたいだ型 symbol ごとの集約
/// 理由: 診断は列の member ごとで partial の宣言ごとの追加は同じ member を重ねること
/// 型ごとに一度だけの <see cref="SequenceEquality.Of"/> の評価と最初の診断の宣言への追加
/// 理由: 診断ごとの全 field の走査の重なり
/// </remarks>
internal sealed class SequenceEqualityFixAll : FixAllProvider
{
    /// <summary>唯一の instance</summary>
    internal static readonly SequenceEqualityFixAll Instance = new();

    /// <summary>範囲の診断をまとめて書く code action</summary>
    /// <param name="fixAllContext">FixAll の context</param>
    /// <returns>型 symbol ごとに集約した書き換えの code action</returns>
    public override Task<CodeAction?> GetFixAsync(FixAllContext fixAllContext) =>
        Task.FromResult<CodeAction?>(
            CodeAction.Create(
                AddSequenceEqualityFix.Title,
                cancellationToken => FixAllAsync(fixAllContext, cancellationToken),
                AddSequenceEqualityFix.EquivalenceKey
            )
        );

    /// <summary>範囲の全ての診断の型への等価の記述</summary>
    /// <param name="context">FixAll の context</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>型 symbol ごとに最初の診断の宣言へ一組だけ足した solution</returns>
    private static async Task<Solution> FixAllAsync(
        FixAllContext context,
        CancellationToken cancellationToken
    )
    {
        var solution = context.Solution;
        var written = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        foreach (
            var (document, diagnostics) in await DiagnosticsByDocument(context)
                .ConfigureAwait(false)
        )
        {
            var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
            var model = await document
                .GetSemanticModelAsync(cancellationToken)
                .ConfigureAwait(false);
            if (root is null || model is null)
                continue;

            var plans = new Dictionary<TypeDeclarationSyntax, SequenceEquality>();
            foreach (
                var diagnostic in diagnostics.OrderBy(diagnostic =>
                    diagnostic.Location.SourceSpan.Start
                )
            )
            {
                if (
                    AddSequenceEqualityFix.Declaration(
                        root,
                        diagnostic.Location.SourceSpan,
                        model,
                        cancellationToken
                    )
                        is not var (declaration, type)
                    || !written.Add(type)
                )
                    continue;

                if (
                    SequenceEquality.Of(type, model, declaration.SpanStart, cancellationToken) is
                    { } equality
                )
                    plans[declaration] = equality;
            }

            if (plans.Count > 0)
                solution = solution.WithDocumentSyntaxRoot(
                    document.Id,
                    root.ReplaceNodes(plans.Keys, (original, current) =>
                        AddSequenceEqualityFix.Insert(current, plans[original])
                    )
                );
        }

        return solution;
    }

    /// <summary>FixAll の範囲の文書ごとの診断</summary>
    /// <param name="context">FixAll の context</param>
    /// <returns>project の文書の順の文書とその診断</returns>
    private static async Task<
        IReadOnlyList<(Document Document, ImmutableArray<Diagnostic> Diagnostics)>
    > DiagnosticsByDocument(FixAllContext context)
    {
        if (context.Scope == FixAllScope.Document && context.Document is { } single)
            return
            [
                (single, await context.GetDocumentDiagnosticsAsync(single).ConfigureAwait(false)),
            ];

        var projects =
            context.Scope == FixAllScope.Solution ? context.Solution.Projects : [context.Project];
        var result = new List<(Document, ImmutableArray<Diagnostic>)>();
        foreach (var project in projects)
        {
            var order = project
                .DocumentIds.Select((id, index) => (id, index))
                .ToDictionary(pair => pair.id, pair => pair.index);
            var inDocuments = (await context.GetAllDiagnosticsAsync(project).ConfigureAwait(false))
                .Where(diagnostic => diagnostic.Location.IsInSource)
                .GroupBy(diagnostic => project.GetDocument(diagnostic.Location.SourceTree))
                .Where(group => group.Key is not null)
                .OrderBy(group => order[group.Key!.Id]);
            result.AddRange(inDocuments.Select(group => (group.Key!, group.ToImmutableArray())));
        }

        return result;
    }
}
