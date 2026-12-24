using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.CodeFixes.Migration;

namespace TypeModeling.CodeFixes.Union;

/// <summary>interface 型の case の値からの union の構築の C# 15 の union 変換への書き換え</summary>
/// <remarks><c>new Pet(animal)</c> から <c>animal</c> への書き換え
/// 構築の前後の trivia の保持</remarks>
[
    ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MigrateUnionInterfaceConversionFix)),
    Shared
]
public sealed class MigrateUnionInterfaceConversionFix : CodeFixProvider
{
    /// <summary>書き換えの一文</summary>
    private const string Title = "interface の case の値からの new を暗黙の union 変換に書き換える";

    /// <summary>書き換えの equivalence key</summary>
    private const string EquivalenceKey = "TypeModeling.MigrateUnionInterfaceConversion";

    /// <summary>直す診断</summary>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ["TYPMOD307"];

    /// <summary>文書と solution の全ての診断の一度での修正</summary>
    /// <returns>同じ file を持つ全ての project で成り立つ診断ごとの書き換えをまとめる FixAll</returns>
    public override FixAllProvider GetFixAllProvider() =>
        new SharedSourceFixAll(WellKnownFixAllProviders.BatchFixer);

    /// <summary>診断の位置の構築を引数の値に置き換える code action の登録</summary>
    /// <param name="context">code fix の context</param>
    /// <returns>登録の完了</returns>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context
            .Document.GetSyntaxRootAsync(context.CancellationToken)
            .ConfigureAwait(false);
        if (
            root
                ?.FindNode(context.Span, getInnermostNodeForTie: true)
                .FirstAncestorOrSelf<BaseObjectCreationExpressionSyntax>()
            is not { ArgumentList.Arguments: { Count: 1 } arguments } creation
        )
            return;

        var value = arguments[0]
            .Expression.WithLeadingTrivia(creation.GetLeadingTrivia())
            .WithTrailingTrivia(creation.GetTrailingTrivia());
        context.RegisterCodeFix(
            CodeAction.Create(
                Title,
                _ =>
                    Task.FromResult(
                        context.Document.WithSyntaxRoot(root.ReplaceNode(creation, value))
                    ),
                EquivalenceKey
            ),
            context.Diagnostics
        );
    }
}
