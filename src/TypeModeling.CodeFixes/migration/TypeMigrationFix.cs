using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace TypeModeling.CodeFixes.Migration;

/// <summary>型の宣言に出た診断から宣言と solution 全体の利用を書き換える移行の code fix の共通の部分</summary>
/// <remarks>
/// 書き換えの範囲は宣言を含む文書と別の文書と project の利用
/// 既定の BatchFixer による診断ごとの変更の文書の差分としての合わせ
/// 宣言の書き換えとその宣言の中の別の型の利用の書き換えが重なるときの片方の破棄
/// FixAll は診断の型を一つずつ前の書き換えを済ませた solution で探し直す順の書き換え
/// </remarks>
public abstract class TypeMigrationFix : CodeFixProvider
{
    /// <summary>書き換えの一文</summary>
    protected abstract string Title { get; }

    /// <summary>書き換えの equivalence key</summary>
    protected abstract string EquivalenceKey { get; }

    /// <summary>診断の型を順に書き換える FixAll</summary>
    /// <returns>前の書き換えを済ませた solution で同じ file を持つ全ての project の次の型を書き換える FixAll</returns>
    public sealed override FixAllProvider GetFixAllProvider() =>
        new SharedSourceFixAll(new SequentialFixAll(this));

    /// <summary>診断の位置の型を書き換える code action の登録</summary>
    /// <param name="context">code fix の context</param>
    /// <returns>登録の完了</returns>
    public sealed override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        if (
            await DiagnosedTypeAsync(context.Document, context.Span, context.CancellationToken)
                .ConfigureAwait(false)
            is not { } type
        )
            return;

        var migrated = await MigrateAsync(
                context.Document.Project.Solution,
                type,
                context.CancellationToken
            )
            .ConfigureAwait(false);
        if (migrated is not null)
            context.RegisterCodeFix(
                CodeAction.Create(Title, _ => Task.FromResult(migrated), EquivalenceKey),
                context.Diagnostics
            );
    }

    /// <summary>型の宣言と利用の書き換え</summary>
    /// <param name="solution">書き換える solution</param>
    /// <param name="type">solution の project の compilation の診断の型</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>書き換えた solution
    /// 書き換えられない形のときの null</returns>
    protected abstract Task<Solution?> MigrateAsync(
        Solution solution,
        INamedTypeSymbol type,
        CancellationToken cancellationToken
    );

    /// <summary>診断の位置の書き換える型</summary>
    /// <param name="document">診断の文書</param>
    /// <param name="span">診断の位置</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>型
    /// 既定は位置の型名を持つ宣言の型
    /// 位置が書き換える型を示さないときの null</returns>
    protected virtual async Task<INamedTypeSymbol?> DiagnosedTypeAsync(
        Document document,
        TextSpan span,
        CancellationToken cancellationToken
    )
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root?.FindToken(span.Start).Parent is not BaseTypeDeclarationSyntax declaration)
            return null;

        var model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        return model?.GetDeclaredSymbol(declaration, cancellationToken) as INamedTypeSymbol;
    }

    /// <summary>範囲の診断の型を前の書き換えを済ませた solution で探し直して順に書き換える FixAll</summary>
    /// <param name="fix">書き換える code fix</param>
    private sealed class SequentialFixAll(TypeMigrationFix fix) : FixAllProvider
    {
        /// <summary>範囲の全ての診断の型を書き換える code action</summary>
        /// <param name="fixAllContext">FixAll の context</param>
        /// <returns>書き換えの code action
        /// 診断が無いときの null</returns>
        public override async Task<CodeAction?> GetFixAsync(FixAllContext fixAllContext)
        {
            var diagnostics = await DiagnosticsAsync(fixAllContext).ConfigureAwait(false);
            var solution = fixAllContext.Solution;
            var targets = new List<(ProjectId Project, string Name)>();
            foreach (var location in diagnostics.Select(diagnostic => diagnostic.Location))
            {
                if (
                    solution.GetDocument(location.SourceTree) is { } document
                    && await fix.DiagnosedTypeAsync(
                            document,
                            location.SourceSpan,
                            fixAllContext.CancellationToken
                        )
                        .ConfigureAwait(false)
                        is { } type
                )
                    targets.Add((document.Project.Id, MetadataName(type)));
            }

            return targets.Count == 0
                ? null
                : CodeAction.Create(
                    fix.Title,
                    token => ApplyAsync(solution, targets.Distinct(), token),
                    fix.EquivalenceKey
                );
        }

        /// <summary>GetTypeByMetadataName で引ける型の名前</summary>
        /// <param name="type">型</param>
        /// <returns>namespace と外側の型を含む metadata 名</returns>
        private static string MetadataName(INamedTypeSymbol type)
        {
            if (type.ContainingType is { } container)
                return MetadataName(container) + "+" + type.MetadataName;

            return type.ContainingNamespace.IsGlobalNamespace
                ? type.MetadataName
                : type.ContainingNamespace.ToDisplayString() + "." + type.MetadataName;
        }

        /// <summary>型を一つずつ書き換えた solution</summary>
        /// <param name="solution">書き換える前の solution</param>
        /// <param name="targets">型を宣言した project と型の metadata 名</param>
        /// <param name="cancellationToken">取消の token</param>
        /// <returns>書き換えた solution</returns>
        private async Task<Solution> ApplyAsync(
            Solution solution,
            IEnumerable<(ProjectId Project, string Name)> targets,
            CancellationToken cancellationToken
        )
        {
            foreach (var (project, name) in targets)
            {
                var compilation = await solution
                    .GetProject(project)!
                    .GetCompilationAsync(cancellationToken)
                    .ConfigureAwait(false);
                if (
                    compilation?.GetTypeByMetadataName(name) is { } type
                    && await fix.MigrateAsync(solution, type, cancellationToken)
                        .ConfigureAwait(false)
                        is { } migrated
                )
                    solution = migrated;
            }

            return solution;
        }

        /// <summary>範囲の code fix が直す診断</summary>
        /// <param name="context">FixAll の context</param>
        /// <returns>文書か project か solution の範囲の診断</returns>
        private static async Task<IEnumerable<Diagnostic>> DiagnosticsAsync(FixAllContext context)
        {
            switch (context.Scope)
            {
                case FixAllScope.Project:
                    return await context
                        .GetAllDiagnosticsAsync(context.Project)
                        .ConfigureAwait(false);
                case FixAllScope.Solution:
                    var all = new List<Diagnostic>();
                    foreach (var project in context.Solution.Projects)
                        all.AddRange(
                            await context.GetAllDiagnosticsAsync(project).ConfigureAwait(false)
                        );
                    return all;
                default:
                    return context.Document is null
                        ? ImmutableArray<Diagnostic>.Empty
                        : await context
                            .GetDocumentDiagnosticsAsync(context.Document)
                            .ConfigureAwait(false);
            }
        }
    }
}
