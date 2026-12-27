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

/// <summary>union の Value への照合の C# 15 の union への照合への書き換え</summary>
/// <remarks>
/// <c>E.Value switch</c> と <c>switch (E.Value)</c> と <c>E.Value is P</c> と組の要素の <c>(E.Value, x) switch</c> の .Value の除去
/// case の値に当たる型を確かめる pattern はそのまま
/// 他の pattern は <c>{ Value: P }</c> に包んだ同じ値への当て
/// 組での Value の位置の pattern の同じ書き換え
/// 要素の名前が外れるための位置の pattern の名前の除去
/// </remarks>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MigrateUnionMatchingFix)), Shared]
public sealed class MigrateUnionMatchingFix : CodeFixProvider
{
    /// <summary>書き換えの一文</summary>
    private const string Title =
        ".Value を外し、case の値を unwrap しない pattern を { Value: p } に包む";

    /// <summary>書き換えの equivalence key</summary>
    private const string EquivalenceKey = "TypeModeling.MigrateUnionMatching";

    /// <summary>直す診断</summary>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ["TYPMOD302"];

    /// <summary>文書と solution の全ての診断の一度での修正</summary>
    /// <returns>同じ file を持つ全ての project で成り立つ診断ごとの書き換えをまとめる FixAll</returns>
    public override FixAllProvider GetFixAllProvider() =>
        new SharedSourceFixAll(WellKnownFixAllProviders.BatchFixer);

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
                                UnionMatchRewrite.Of(matching, match, model, cancellationToken)
                            )
                        )
                    ),
                EquivalenceKey
            ),
            context.Diagnostics
        );
    }
}
