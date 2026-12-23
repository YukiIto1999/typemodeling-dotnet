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

namespace TypeModeling.CodeFixes.Union;

/// <summary>層になった Value への照合の C# 15 の一つの入れ子の pattern への書き換え</summary>
/// <remarks>
/// 外側は <see cref="MigrateUnionMatchingFix"/> と同じ修正
/// <c>T d => d.M.Value switch { Pi when gi => Ei }</c> の層の
/// 内側の arm ごとの <c>T { M: Pi } [d] when gi => Ei</c> への展開
/// T が M を一つの位置で取り出す Deconstruct を持つときの <c>T(Pi)</c> の記述
/// d は内側の arm が使うときだけの残し
/// switch 文での層の節の内側の節ごとの展開と内側の default の展開した節の最後への配置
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
    /// <returns>診断ごとの書き換えをまとめる既定の FixAll</returns>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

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
            || root.FindNode(context.Span, getInnermostNodeForTie: true)
                .FirstAncestorOrSelf<MemberAccessExpressionSyntax>()
                is not { Parent: { } matching }
            || UnionValueMatching.Of(matching, model, context.CancellationToken) is not { } match
            || LayeredUnionMatching.Of(matching, model, context.CancellationToken)
                is not { IsEmpty: false } layers
        )
            return;

        context.RegisterCodeFix(
            CodeAction.Create(
                Title,
                cancellationToken =>
                    Task.FromResult(
                        context.Document.WithSyntaxRoot(
                            root.ReplaceNode(
                                matching,
                                Rewrite(matching, match, layers, model, cancellationToken)
                            )
                        )
                    ),
                EquivalenceKey
            ),
            context.Diagnostics
        );
    }

    /// <summary>層を展開した union への照合</summary>
    /// <param name="matching">元の tree の外側の switch 式か switch 文</param>
    /// <param name="match">外側の照合の Value と union</param>
    /// <param name="layers">外側の層</param>
    /// <param name="model">元の tree の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>.Value を外して層を展開した照合</returns>
    private static SyntaxNode Rewrite(
        SyntaxNode matching,
        UnionValueMatch match,
        ImmutableArray<LayeredUnionMatch> layers,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        var expansion = new NestedUnionExpansion(
            new UnionPatternMigration(model, match.Union),
            layers.ToDictionary(layer => layer.Outer),
            model,
            cancellationToken
        );
        var governing = UnionPatternSyntax.WithoutValue(match.Subjects[0]);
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
