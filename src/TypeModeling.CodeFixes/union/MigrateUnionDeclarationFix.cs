using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using TypeModeling.Analyzers.Diagnostics.Migration;
using TypeModeling.CodeFixes.Migration;

namespace TypeModeling.CodeFixes.Union;

/// <summary>[Union] と partial void Case の宣言の C# 15 の union 宣言への書き換え</summary>
/// <remarks>
/// <c>[Union] public partial struct Pet { partial void Case(Cat value); partial void Case(Dog value); }</c> を
/// <c>public union Pet(Cat, Dog);</c> への書き換え
/// 他の宣言か partial の member が残るときだけの partial の保持
/// 修飾子・他の属性・文書化の comment・他の member の保持
/// 値型の case を持つ型の生成した HasValue と TryGetValue の利用の照合への書き換え
/// 一つの照合に書けない利用のある HasValue と TryGetValue の本体への記述
/// 他の partial の宣言の union の宣言への書き換え(理由: struct と union の partial の宣言の混在の不可)
/// Case を複数の partial の宣言(別の文書を含む)に分けた型での最初の Case を持つ宣言への全ての case 型の順の並べと他の宣言の Case の削除
/// </remarks>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MigrateUnionDeclarationFix)), Shared]
public sealed class MigrateUnionDeclarationFix : TypeMigrationFix
{
    /// <summary>直す診断</summary>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } =
    ["TYPMOD301", "TYPMOD308"];

    /// <summary>書き換えの一文</summary>
    protected override string Title => "[Union] の Case の宣言を C# 15 の union 宣言に書き換える";

    /// <summary>書き換えの equivalence key</summary>
    protected override string EquivalenceKey => "TypeModeling.MigrateUnionDeclaration";

    /// <summary>型の全ての partial の宣言と生成した member の利用を書き換えた solution</summary>
    /// <param name="solution">書き換える前の solution</param>
    /// <param name="type">書き換える型</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>利用を照合に書き換えた solution
    /// 照合が利用の文書にエラーを足すときの利用のある member を宣言に残した solution
    /// 書き換えの対象でない型のときの null</returns>
    protected override async Task<Solution?> MigrateAsync(
        Solution solution,
        INamedTypeSymbol type,
        CancellationToken cancellationToken
    )
    {
        if (UnionDeclarationMigration.Of(type, cancellationToken) is not { } target)
            return null;

        var matched = await UnionValueReads
            .PlanAsync(solution, type, rewrites: true, cancellationToken)
            .ConfigureAwait(false);
        var migrated = await ApplyAsync(solution, type, target, matched, cancellationToken)
            .ConfigureAwait(false);
        foreach (var document in matched.Changes.Keys)
        {
            if (
                await ErrorsAsync(migrated.GetDocument(document)!, cancellationToken)
                    .ConfigureAwait(false)
                > await ErrorsAsync(solution.GetDocument(document)!, cancellationToken)
                    .ConfigureAwait(false)
            )
            {
                var kept = await UnionValueReads
                    .PlanAsync(solution, type, rewrites: false, cancellationToken)
                    .ConfigureAwait(false);
                return await ApplyAsync(solution, type, target, kept, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        return migrated;
    }

    /// <summary>宣言と利用の変更を当てた solution</summary>
    /// <param name="solution">書き換える前の solution</param>
    /// <param name="type">書き換える型</param>
    /// <param name="target">書き換えの対象</param>
    /// <param name="reads">生成した member の利用の書き換え</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>書き換えた solution</returns>
    private static async Task<Solution> ApplyAsync(
        Solution solution,
        INamedTypeSymbol type,
        UnionDeclarationTarget target,
        UnionReadPlan reads,
        CancellationToken cancellationToken
    )
    {
        var declarations = await DeclarationsAsync(
                solution,
                type,
                target,
                reads.Kept,
                cancellationToken
            )
            .ConfigureAwait(false);
        var changes = reads
            .Changes.Select(pair => (Document: pair.Key, Edits: pair.Value))
            .Concat(declarations)
            .GroupBy(change => change.Document, change => change.Edits);
        var migrated = solution;
        foreach (var document in changes)
        {
            var text = await solution
                .GetDocument(document.Key)!
                .GetTextAsync(cancellationToken)
                .ConfigureAwait(false);
            migrated = migrated.WithDocumentText(
                document.Key,
                text.WithChanges(
                    document.SelectMany(edits => edits).OrderBy(change => change.Span.Start)
                )
            );
        }

        return migrated;
    }

    /// <summary>型の全ての partial の宣言を union の宣言にする変更</summary>
    /// <param name="solution">書き換える前の solution</param>
    /// <param name="type">書き換える型</param>
    /// <param name="target">書き換えの対象</param>
    /// <param name="kept">宣言に残す生成した member</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>文書ごとの text の変更</returns>
    /// <remarks>generator の生成した宣言の書き換えの省略
    /// 理由: 文書を持たず [Union] を外すと生成されなくなること</remarks>
    private static async Task<
        List<(DocumentId Document, List<TextChange> Edits)>
    > DeclarationsAsync(
        Solution solution,
        INamedTypeSymbol type,
        UnionDeclarationTarget target,
        ImmutableArray<ISymbol> kept,
        CancellationToken cancellationToken
    )
    {
        var trees = type
            .DeclaringSyntaxReferences.Select(reference => reference.GetSyntax(cancellationToken))
            .OfType<TypeDeclarationSyntax>()
            .GroupBy(declaration => declaration.SyntaxTree)
            .Where(tree => MigrationSyntax.UserDocument(solution, tree.Key) is not null)
            .ToArray();
        var models = new Dictionary<SyntaxTree, SemanticModel>();
        foreach (var tree in trees)
            models[tree.Key] = (
                await solution
                    .GetDocument(tree.Key)!
                    .GetSemanticModelAsync(cancellationToken)
                    .ConfigureAwait(false)
            )!;

        var body = UnionBody.Of(target, kept, models);
        return
        [
            .. trees.Select(tree =>
                (
                    solution.GetDocument(tree.Key)!.Id,
                    tree.SelectMany(declaration =>
                            UnionDeclarationEdits.Changes(
                                declaration,
                                [
                                    .. target.Cases.Where(method =>
                                        Same(method.Parent!, declaration)
                                    ),
                                ],
                                Same(declaration, target.Declaration) ? body : null,
                                target.IsPartial,
                                models[tree.Key],
                                cancellationToken
                            )
                        )
                        .ToList()
                )
            ),
        ];
    }

    /// <summary>利用の文書のエラーの数</summary>
    /// <param name="document">利用の文書</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>compiler のエラーの数</returns>
    /// <remarks>
    /// 照合への書き換えだけで増えるエラー
    /// 合わなかったときの値の決まらない pattern の変数(out の変数との違い)
    /// 式木の中の union への照合
    /// C# 15 より前の版の project からの union への照合
    /// </remarks>
    private static async Task<int> ErrorsAsync(
        Document document,
        CancellationToken cancellationToken
    )
    {
        var model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        return model!
            .GetDiagnostics(cancellationToken: cancellationToken)
            .Count(diagnostic => diagnostic.DefaultSeverity == DiagnosticSeverity.Error);
    }

    /// <summary>同じ宣言かの判定</summary>
    /// <param name="left">宣言</param>
    /// <param name="right">宣言</param>
    /// <returns>同じ tree の同じ範囲なら true</returns>
    private static bool Same(SyntaxNode left, SyntaxNode right) =>
        left.SyntaxTree == right.SyntaxTree && left.Span == right.Span;
}
