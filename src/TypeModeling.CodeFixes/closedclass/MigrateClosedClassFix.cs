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
using Microsoft.CodeAnalysis.Text;
using TypeModeling.Analyzers.Facts;
using TypeModeling.CodeFixes.Migration;

namespace TypeModeling.CodeFixes.ClosedClass;

/// <summary>[Closed] abstract の class と record の C# 15 の closed の宣言への書き換え</summary>
/// <remarks>
/// 全ての partial の宣言からの Closed 属性と abstract の除去
/// abstract の位置への closed の配置
/// 複数の文書にまたがりうる宣言のための solution の書き換え
/// </remarks>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MigrateClosedClassFix)), Shared]
public sealed class MigrateClosedClassFix : CodeFixProvider
{
    /// <summary>書き換えの一文</summary>
    private const string Title = "[Closed] と abstract を外し、C# 15 の closed を付ける";

    /// <summary>書き換えの equivalence key</summary>
    private const string EquivalenceKey = "TypeModeling.MigrateClosedClass";

    /// <summary>C# 15 の closed の修飾子
    /// Roslyn 4.14 が keyword を持たないための識別子の token での記述と文書の text からの再 parse</summary>
    private const string ClosedModifier = "closed";

    /// <summary>直す診断</summary>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ["TYPMOD303"];

    /// <summary>文書と solution の全ての診断の一度での修正</summary>
    /// <returns>同じ file を持つ全ての project で成り立つ診断ごとの書き換えをまとめる FixAll</returns>
    public override FixAllProvider GetFixAllProvider() =>
        new SharedSourceFixAll(WellKnownFixAllProviders.BatchFixer);

    /// <summary>診断の位置の Closed 属性を持つ型を書き換える code action の登録</summary>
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
            root?.FindNode(context.Span).FirstAncestorOrSelf<TypeDeclarationSyntax>()
                is not { } declaration
            || model?.GetDeclaredSymbol(declaration, context.CancellationToken) is not { } type
        )
            return;

        var solution = context.Document.Project.Solution;
        context.RegisterCodeFix(
            CodeAction.Create(
                Title,
                cancellationToken => Migrate(solution, type, cancellationToken),
                EquivalenceKey
            ),
            context.Diagnostics
        );
    }

    /// <summary>型の全ての partial の宣言を書き換えた solution</summary>
    /// <param name="solution">書き換える前の solution</param>
    /// <param name="type">[Closed] abstract の型</param>
    /// <param name="cancellationToken">書き換えの cancellation token</param>
    /// <returns>宣言を含む全ての文書を書き換えた solution</returns>
    private static async Task<Solution> Migrate(
        Solution solution,
        INamedTypeSymbol type,
        CancellationToken cancellationToken
    )
    {
        var migrated = solution;
        foreach (
            var declarations in type.DeclaringSyntaxReferences.GroupBy(reference =>
                reference.SyntaxTree
            )
        )
        {
            if (
                solution.GetDocument(declarations.Key) is not { } document
                || await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false)
                    is not { } model
            )
                continue;

            var root = await declarations.Key.GetRootAsync(cancellationToken).ConfigureAwait(false);
            var rewritten = root.ReplaceNodes(
                declarations
                    .Select(reference => reference.GetSyntax(cancellationToken))
                    .OfType<TypeDeclarationSyntax>(),
                (original, _) => Rewrite(original, model, cancellationToken)
            );
            var text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
            migrated = migrated.WithDocumentText(
                document.Id,
                SourceText.From(rewritten.ToFullString(), text.Encoding, text.ChecksumAlgorithm)
            );
        }

        return migrated;
    }

    /// <summary>Closed 属性を外して abstract を closed に替えた宣言</summary>
    /// <param name="declaration">型の partial の宣言の一つ</param>
    /// <param name="model">宣言を含む文書の semantic model</param>
    /// <param name="cancellationToken">書き換えの cancellation token</param>
    /// <returns>書き換えた宣言
    /// 最初の属性の list を消したときの宣言の先頭の trivia の次の token への移動</returns>
    private static TypeDeclarationSyntax Rewrite(
        TypeDeclarationSyntax declaration,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        var lists = new List<AttributeListSyntax>();
        foreach (var list in declaration.AttributeLists)
        {
            var kept = list
                .Attributes.Where(attribute =>
                    !IsClosedAttribute(attribute, model, cancellationToken)
                )
                .ToArray();
            if (kept.Length == list.Attributes.Count)
                lists.Add(list);
            else if (kept.Length > 0)
                lists.Add(
                    list.WithAttributes(
                        SyntaxFactory.SeparatedList(
                            kept,
                            list.Attributes.GetSeparators().Take(kept.Length - 1)
                        )
                    )
                );
        }

        var rewritten = declaration
            .WithAttributeLists(SyntaxFactory.List(lists))
            .WithModifiers(SyntaxFactory.TokenList(declaration.Modifiers.Select(Closed)));
        var firstListRemoved =
            declaration.AttributeLists.Count > 0 && !lists.Contains(declaration.AttributeLists[0]);
        return firstListRemoved
            ? rewritten.WithLeadingTrivia(declaration.GetLeadingTrivia())
            : rewritten;
    }

    /// <summary>TypeModeling の Closed 属性かの判定</summary>
    /// <param name="attribute">宣言の属性</param>
    /// <param name="model">宣言を含む文書の semantic model</param>
    /// <param name="cancellationToken">書き換えの cancellation token</param>
    /// <returns>Closed 属性の構築なら true</returns>
    private static bool IsClosedAttribute(
        AttributeSyntax attribute,
        SemanticModel model,
        CancellationToken cancellationToken
    ) =>
        model.GetSymbolInfo(attribute, cancellationToken).Symbol?.ContainingType?.ToDisplayString()
        == ClosedTypeSet.ClosedAttributeMetadataName;

    /// <summary>abstract を closed に替えた修飾子</summary>
    /// <param name="modifier">宣言の修飾子</param>
    /// <returns>abstract のときの同じ trivia の closed か他のそのままの token</returns>
    private static SyntaxToken Closed(SyntaxToken modifier) =>
        modifier.IsKind(SyntaxKind.AbstractKeyword)
            ? SyntaxFactory.Identifier(
                modifier.LeadingTrivia,
                ClosedModifier,
                modifier.TrailingTrivia
            )
            : modifier;
}
