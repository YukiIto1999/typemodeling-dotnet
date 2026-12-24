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

/// <summary>union の Value への照合の C# 15 の union への照合への書き換え</summary>
/// <remarks>
/// <c>E.Value switch</c> と <c>switch (E.Value)</c> と <c>E.Value is P</c> と組の要素の <c>(E.Value, x) switch</c> の .Value の除去
/// case の値に当たる型を確かめる pattern はそのまま
/// 他の pattern は <c>{ Value: P }</c> に包んだ同じ値への当て
/// 組での Value の位置の pattern の同じ書き換え
/// 要素の名前が外れるための位置の pattern の名前の除去
/// </remarks>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MigrateUnionMatchingFix)), Shared]
public sealed partial class MigrateUnionMatchingFix : CodeFixProvider
{
    /// <summary>書き換えの一文</summary>
    private const string Title =
        ".Value を外し、case の値を unwrap しない pattern を { Value: p } に包む";

    /// <summary>書き換えの equivalence key</summary>
    private const string EquivalenceKey = "TypeModeling.MigrateUnionMatching";

    /// <summary>直す診断</summary>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ["TYPMOD302"];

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
                is not { } access
            || UnionValueMatching.Matching(access) is not { } matching
            || UnionValueMatching.Of(matching, model, context.CancellationToken) is not { } match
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
                                Rewrite(matching, match, model, cancellationToken)
                            )
                        )
                    ),
                EquivalenceKey
            ),
            context.Diagnostics
        );
    }

    /// <summary>Value への照合と同じ値に当たる union への照合</summary>
    /// <param name="matching">元の tree の照合の構文</param>
    /// <param name="match">照合する Value と union</param>
    /// <param name="model">元の tree の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>.Value を外して pattern を移した照合</returns>
    internal static SyntaxNode Rewrite(
        SyntaxNode matching,
        UnionValueMatch match,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!match.Direct)
            return RewriteTuple(matching, match, model);

        var migration = new UnionPatternMigration(model, match.Union);
        var governing = UnionPatternSyntax.WithoutValue(match.Subjects[0]);
        return matching switch
        {
            SwitchExpressionSyntax switchExpression => switchExpression
                .WithArms(
                    SyntaxFactory.SeparatedList(
                        switchExpression.Arms.Select(arm =>
                            arm.WithPattern(migration.Rewrite(arm.Pattern))
                        ),
                        switchExpression.Arms.GetSeparators()
                    )
                )
                .WithGoverningExpression(governing),
            SwitchStatementSyntax switchStatement => switchStatement
                .WithSections(
                    SyntaxFactory.List(
                        switchStatement.Sections.Select(section =>
                            section.WithLabels(
                                SyntaxFactory.List(section.Labels.Select(migration.Rewrite))
                            )
                        )
                    )
                )
                .WithExpression(governing),
            IsPatternExpressionSyntax isPattern => isPattern
                .WithPattern(migration.Rewrite(isPattern.Pattern))
                .WithExpression(governing),
            BinaryExpressionSyntax { Right: TypeSyntax type } isType
                when migration.Compatible(type) => isType.WithLeft(governing),
            BinaryExpressionSyntax { Right: TypeSyntax type } isType => SyntaxFactory
                .IsPatternExpression(
                    governing,
                    isType.OperatorToken,
                    UnionPatternSyntax.Wrap(SyntaxFactory.TypePattern(type))
                )
                .WithTriviaFrom(isType),
            _ => matching,
        };
    }
}
