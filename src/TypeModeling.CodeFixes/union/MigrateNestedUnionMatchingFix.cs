using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Diagnostics.Migration;
using TypeModeling.CodeFixes.Migration;

namespace TypeModeling.CodeFixes.Union;

/// <summary>層になった union の照合の C# 15 の一つの入れ子の pattern への書き換え</summary>
/// <remarks>
/// 外側は <see cref="MigrateUnionMatchingFix"/> と同じ修正
/// <c>T d => d.M.Value switch { Pi when gi => Ei }</c> の層の
/// 内側の arm ごとの <c>T { M: Pi } [d] when gi => Ei</c> への展開
/// T が M を一つの位置で取り出す Deconstruct を持つときの <c>T(Pi)</c> の記述
/// d は内側の arm が使うときだけの残し
/// switch 文での層の節の内側の節ごとの展開と内側の default の展開した節の最後への配置
/// 三段以上の層の最も内側からの順の一度での展開
/// </remarks>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MigrateNestedUnionMatchingFix)), Shared]
public sealed class MigrateNestedUnionMatchingFix : CodeFixProvider
{
    /// <summary>書き換えの一文</summary>
    private const string Title = "入れ子の .Value の switch を一つの入れ子の pattern に書き換える";

    /// <summary>書き換えの equivalence key</summary>
    private const string EquivalenceKey = "TypeModeling.MigrateNestedUnionMatching";

    /// <summary>直す診断</summary>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ["TYPMOD306"];

    /// <summary>文書と solution の全ての診断の一度での修正</summary>
    /// <returns>同じ file を持つ全ての project で成り立つ照合の層を文書ごとに内側から展開する FixAll
    /// 理由: 三段以上の層での診断ごとの書き換えの範囲の重なり</returns>
    public override FixAllProvider GetFixAllProvider() =>
        new SharedSourceFixAll(
            FixAllProvider.Create(
                async (context, document, diagnostics) =>
                    await document
                        .GetSyntaxRootAsync(context.CancellationToken)
                        .ConfigureAwait(false)
                        is { } root
                        ? await FlattenAsync(
                                document,
                                root,
                                diagnostics
                                    .Select(diagnostic =>
                                        UnionValueMatching.At(root, diagnostic.Location.SourceSpan)
                                    )
                                    .OfType<SyntaxNode>()
                                    .Distinct(),
                                context.CancellationToken
                            )
                            .ConfigureAwait(false)
                        : document
            )
        );

    /// <summary>診断の位置の照合を書き換える code action の登録</summary>
    /// <param name="context">code fix の context</param>
    /// <returns>登録の完了</returns>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context
            .Document.GetSyntaxRootAsync(context.CancellationToken)
            .ConfigureAwait(false);
        var model = await context
            .Document.GetSemanticModelAsync(context.CancellationToken)
            .ConfigureAwait(false);
        if (
            root is null
            || model is null
            || UnionValueMatching.At(root, context.Span) is not { } matching
        )
            return;

        var layered = Layered(matching, model, context.CancellationToken);
        if (layered.Count == 0)
            return;

        context.RegisterCodeFix(
            CodeAction.Create(
                Title,
                cancellationToken =>
                    FlattenAsync(context.Document, root, layered, cancellationToken),
                EquivalenceKey
            ),
            context.Diagnostics
        );
    }

    /// <summary>層を持つ照合とその層の内側の層を持つ照合</summary>
    /// <param name="matching">外側の照合</param>
    /// <param name="model">照合の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>外側からの順の照合
    /// 層が無ければ空</returns>
    private static List<SyntaxNode> Layered(
        SyntaxNode matching,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        var layered = new List<SyntaxNode>();
        if (LayeredUnionMatching.Of(matching, model, cancellationToken) is { } match)
        {
            layered.Add(matching);
            layered.AddRange(
                match.Layers.SelectMany(layer => Layered(layer.Inner, model, cancellationToken))
            );
        }

        return layered;
    }

    /// <summary>照合の層を最も内側から一つずつ展開した文書</summary>
    /// <param name="document">元の文書</param>
    /// <param name="root">元の文書の root</param>
    /// <param name="matchings">層を持つ照合</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>層を展開した文書</returns>
    /// <remarks>内側の展開の後の文書の semantic model での外側の層の判定
    /// 理由: 内側の展開で変わる外側の arm の並び</remarks>
    private static async Task<Document> FlattenAsync(
        Document document,
        SyntaxNode root,
        IEnumerable<SyntaxNode> matchings,
        CancellationToken cancellationToken
    )
    {
        var marks = matchings.ToDictionary(matching => matching, _ => new SyntaxAnnotation());
        var flattened = document.WithSyntaxRoot(
            root.ReplaceNodes(marks.Keys, (original, current) =>
                current.WithAdditionalAnnotations(marks[original])
            )
        );
        foreach (
            var mark in marks
                .OrderByDescending(pair => pair.Key.SpanStart)
                .ThenBy(pair => pair.Key.Span.Length)
                .Select(pair => pair.Value)
        )
        {
            var current = await flattened
                .GetSyntaxRootAsync(cancellationToken)
                .ConfigureAwait(false);
            var model = await flattened
                .GetSemanticModelAsync(cancellationToken)
                .ConfigureAwait(false);
            if (current is null || model is null)
                return document;

            var matching = current.GetAnnotatedNodes(mark).Single();
            if (LayeredUnionMatching.Of(matching, model, cancellationToken) is { } match)
                flattened = flattened.WithSyntaxRoot(
                    current.ReplaceNode(
                        matching,
                        Rewrite(matching, match, model, cancellationToken)
                    )
                );
        }

        return flattened;
    }

    /// <summary>層を展開した union への照合</summary>
    /// <param name="matching">元の tree の外側の switch 式か switch 文</param>
    /// <param name="match">外側の照合の対象と層</param>
    /// <param name="model">元の tree の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>.Value を外して層を展開した照合</returns>
    private static SyntaxNode Rewrite(
        SyntaxNode matching,
        LayeredUnionMatches match,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        var expansion = new NestedUnionExpansion(
            new UnionPatternMigration(model, match.Subject),
            match.Layers.ToDictionary(layer => layer.Outer),
            model,
            cancellationToken
        );
        var governing = UnionPatternSyntax.WithoutValue(match.Subject);
        return matching switch
        {
            SwitchExpressionSyntax switchExpression => expansion
                .Arms(switchExpression)
                .WithGoverningExpression(governing),
            SwitchStatementSyntax switchStatement => expansion
                .Sections(switchStatement)
                .WithExpression(governing),
            _ => matching,
        };
    }
}
