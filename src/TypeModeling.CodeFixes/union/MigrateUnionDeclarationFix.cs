using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Diagnostics.Migration;

namespace TypeModeling.CodeFixes.Union;

/// <summary>[Union] と partial void Case の宣言を、C# 15 の union 宣言に書き換える</summary>
/// <remarks>
/// <c>[Union] public partial struct Pet { partial void Case(Cat value); partial void Case(Dog value); }</c> を
/// <c>public partial union Pet(Cat, Dog);</c> にする。修飾子、他の属性、文書化の comment、他の member を保ち、
/// 他の partial の宣言も union の宣言にする(struct と union の partial の宣言は混ぜられない)。
/// Case を複数の partial の宣言(別の文書を含む)に分けた型は、最初の Case を持つ宣言に全ての case 型を順に並べ、他の宣言の Case を消す
/// </remarks>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MigrateUnionDeclarationFix)), Shared]
public sealed class MigrateUnionDeclarationFix : CodeFixProvider
{
    /// <summary>書き換えの一文</summary>
    private const string Title = "[Union] の Case の宣言を C# 15 の union 宣言に書き換える";

    /// <summary>書き換えの equivalence key</summary>
    private const string EquivalenceKey = "TypeModeling.MigrateUnionDeclaration";

    /// <summary>直す診断</summary>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ["TYPMOD301"];

    /// <summary>文書と solution の全ての診断を一度に直す</summary>
    /// <returns>診断ごとの書き換えをまとめる既定の FixAll</returns>
    /// <remarks>診断は型ごとに一つで、型ごとの書き換えは他の型の宣言に触れないので、書き換えを合わせられる</remarks>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <summary>診断の位置の型を書き換える code action の登録</summary>
    /// <param name="context">code fix の context</param>
    /// <returns>登録の完了</returns>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (root?.FindToken(context.Span.Start).Parent?.FirstAncestorOrSelf<TypeDeclarationSyntax>() is not { } declaration ||
            model?.GetDeclaredSymbol(declaration, context.CancellationToken) is not INamedTypeSymbol type ||
            UnionDeclarationMigration.Migratable(type, context.CancellationToken) is not { } migratable)
            return;

        context.RegisterCodeFix(
            CodeAction.Create(Title, token => Migrate(context.Document.Project.Solution, type, migratable.Declaration, migratable.Cases, token), EquivalenceKey),
            context.Diagnostics);
    }

    /// <summary>型の全ての partial の宣言を union の宣言に書き換えた solution</summary>
    /// <param name="solution">書き換える前の solution</param>
    /// <param name="type">書き換える型</param>
    /// <param name="caseDeclaration">case 型の並びを置く partial の宣言</param>
    /// <param name="cases">全ての partial の宣言の Case の宣言</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>書き換えた solution</returns>
    /// <remarks>generator の生成した宣言は文書を持たず、[Union] を外すと生成されなくなるので書き換えない</remarks>
    private static async Task<Solution> Migrate(
        Solution solution,
        INamedTypeSymbol type,
        TypeDeclarationSyntax caseDeclaration,
        ImmutableArray<MethodDeclarationSyntax> cases,
        CancellationToken cancellationToken)
    {
        var trees = type.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax(cancellationToken))
            .OfType<TypeDeclarationSyntax>()
            .GroupBy(declaration => declaration.SyntaxTree);
        var documents = new List<(Document Document, IGrouping<SyntaxTree, TypeDeclarationSyntax> Declarations)>();
        var models = new Dictionary<SyntaxTree, SemanticModel>();
        foreach (var declarations in trees)
        {
            if (solution.GetDocument(declarations.Key) is not { } document || document is SourceGeneratedDocument)
                continue;

            documents.Add((document, declarations));
            models[declarations.Key] = (await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false))!;
        }

        var caseList = UnionDeclarationEdits.CaseList(cases, caseDeclaration, models);
        var migrated = solution;
        foreach (var (document, declarations) in documents)
        {
            var text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
            var changes = declarations
                .SelectMany(declaration => UnionDeclarationEdits.Changes(
                    declaration,
                    [.. cases.Where(method => Same(method.Parent!, declaration))],
                    Same(declaration, caseDeclaration) ? caseList : null,
                    models[declarations.Key],
                    cancellationToken))
                .OrderBy(change => change.Span.Start);
            migrated = migrated.WithDocumentText(document.Id, text.WithChanges(changes));
        }

        return migrated;
    }

    /// <summary>同じ宣言かの判定</summary>
    /// <param name="left">宣言</param>
    /// <param name="right">宣言</param>
    /// <returns>同じ tree の同じ範囲なら true</returns>
    private static bool Same(SyntaxNode left, SyntaxNode right) => left.SyntaxTree == right.SyntaxTree && left.Span == right.Span;
}
