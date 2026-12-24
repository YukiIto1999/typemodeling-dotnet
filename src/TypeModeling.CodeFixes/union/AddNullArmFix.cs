using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Diagnostics.UnionNull;
using TypeModeling.Analyzers.Exhaustiveness;

namespace TypeModeling.CodeFixes.Union;

/// <summary>null を扱わない union の Value の switch 式への null の arm の追加</summary>
/// <remarks>
/// 足す arm は <c>null => throw new global::System.NotImplementedException()</c> の利用者が扱いを書く場所の印
/// 組の要素の Value では <c>(null, _)</c> のように診断が示す位置だけを null とする pattern の arm
/// </remarks>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AddNullArmFix)), Shared]
public sealed class AddNullArmFix : CodeFixProvider
{
    /// <summary>書き換えの一文</summary>
    private const string Title = "null の arm を足す";

    /// <summary>書き換えの equivalence key</summary>
    private const string EquivalenceKey = "TypeModeling.AddNullArm";

    /// <summary>直す診断</summary>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ["TYPMOD028"];

    /// <summary>文書と solution の全ての診断の一度での修正</summary>
    /// <returns>診断ごとの書き換えをまとめる既定の FixAll</returns>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <summary>診断の位置の switch 式に null の arm を足す code action の登録</summary>
    /// <param name="context">code fix の context</param>
    /// <returns>登録の完了</returns>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context
            .Document.GetSyntaxRootAsync(context.CancellationToken)
            .ConfigureAwait(false);
        if (
            root?.FindToken(context.Span.Start).Parent
            is not SwitchExpressionSyntax { Arms.Count: > 0 } switchExpression
        )
            return;

        foreach (var diagnostic in context.Diagnostics)
        {
            var pattern = diagnostic.Properties[UnionNullAnalyzer.NullPatternProperty]!;
            context.RegisterCodeFix(
                CodeAction.Create(
                    Title,
                    _ =>
                        Task.FromResult(
                            context.Document.WithSyntaxRoot(
                                root.ReplaceNode(
                                    switchExpression,
                                    WithNullArm(switchExpression, pattern)
                                )
                            )
                        ),
                    EquivalenceKey
                ),
                diagnostic
            );
        }
    }

    /// <summary>最後に null の arm を足した switch 式</summary>
    /// <param name="switchExpression">元の switch 式</param>
    /// <param name="pattern">扱わない null の値に当たる入力全体への pattern</param>
    /// <returns>最後の arm と同じ字下げで null の arm を足した switch 式
    /// 後ろの comma の有無は元のとおり</returns>
    private static SwitchExpressionSyntax WithNullArm(
        SwitchExpressionSyntax switchExpression,
        string pattern
    )
    {
        var arms = switchExpression.Arms;
        var last = arms[arms.Count - 1];
        var separators = arms.GetSeparators().ToList();
        var nullArm = ExhaustivenessProbe
            .Arms([pattern], "throw new global::System.NotImplementedException()")[0]
            .NormalizeWhitespace()
            .WithLeadingTrivia(last.GetLeadingTrivia());
        if (separators.Count == arms.Count)
        {
            var trailing = separators[separators.Count - 1];
            separators.Add(
                SyntaxFactory
                    .Token(SyntaxKind.CommaToken)
                    .WithTrailingTrivia(trailing.TrailingTrivia)
            );
            return switchExpression.WithArms(
                SyntaxFactory.SeparatedList(arms.Add(nullArm), separators)
            );
        }

        separators.Add(
            SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(last.GetTrailingTrivia())
        );
        var nodes = arms.Replace(last, last.WithoutTrailingTrivia())
            .Add(nullArm.WithTrailingTrivia(last.GetTrailingTrivia()));
        return switchExpression.WithArms(SyntaxFactory.SeparatedList(nodes, separators));
    }
}
