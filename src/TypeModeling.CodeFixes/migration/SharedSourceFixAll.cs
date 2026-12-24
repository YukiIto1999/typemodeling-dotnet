using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;

namespace TypeModeling.CodeFixes.Migration;

/// <summary>同じ file を持つ全ての project で成り立つ書き換えだけをまとめる移行の FixAll</summary>
/// <remarks>
/// 同じ file を持つ project の例: 複数の target framework の project
/// 片方の project だけの診断の書き換えの省略
/// 理由: 言語の版か参照の違う他の project でのその書き方の compile の失敗と Roslyn が file に書く食い違いの印
/// </remarks>
/// <param name="inner">残した診断を書き換える FixAll</param>
internal sealed class SharedSourceFixAll(FixAllProvider inner) : FixAllProvider
{
    /// <summary>範囲の残した診断を書き換える code action</summary>
    /// <param name="fixAllContext">FixAll の context</param>
    /// <returns>書き換えの code action
    /// 書き換える診断が無いときの null</returns>
    public override Task<CodeAction?> GetFixAsync(FixAllContext fixAllContext)
    {
        var reports = new SharedReports(fixAllContext);
        return inner.GetFixAsync(
            fixAllContext.Document is { } document
                ? new FixAllContext(
                    document,
                    fixAllContext.CodeFixProvider,
                    fixAllContext.Scope,
                    fixAllContext.CodeActionEquivalenceKey!,
                    fixAllContext.DiagnosticIds,
                    reports,
                    fixAllContext.CancellationToken
                )
                : new FixAllContext(
                    fixAllContext.Project,
                    fixAllContext.CodeFixProvider,
                    fixAllContext.Scope,
                    fixAllContext.CodeActionEquivalenceKey!,
                    fixAllContext.DiagnosticIds,
                    reports,
                    fixAllContext.CancellationToken
                )
        );
    }

    /// <summary>同じ file を持つ全ての project に出た診断</summary>
    /// <param name="context">元の診断を持つ FixAll の context</param>
    private sealed class SharedReports(FixAllContext context) : FixAllContext.DiagnosticProvider
    {
        /// <summary>文書ごとの診断の ID と位置</summary>
        private readonly Dictionary<DocumentId, HashSet<(string Id, int Start)>> _reported = [];

        public override async Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(
            Project project,
            CancellationToken cancellationToken
        ) =>
            await SharedAsync(
                    await context.GetAllDiagnosticsAsync(project).ConfigureAwait(false),
                    cancellationToken
                )
                .ConfigureAwait(false);

        public override async Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(
            Document document,
            CancellationToken cancellationToken
        ) =>
            await SharedAsync(
                    await context.GetDocumentDiagnosticsAsync(document).ConfigureAwait(false),
                    cancellationToken
                )
                .ConfigureAwait(false);

        public override async Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(
            Project project,
            CancellationToken cancellationToken
        ) => await context.GetProjectDiagnosticsAsync(project).ConfigureAwait(false);

        /// <summary>同じ file を持つ他の文書の全てに同じ診断の出た診断</summary>
        /// <param name="diagnostics">診断</param>
        /// <param name="cancellationToken">取消の token</param>
        /// <returns>書き換える診断</returns>
        private async Task<IEnumerable<Diagnostic>> SharedAsync(
            IEnumerable<Diagnostic> diagnostics,
            CancellationToken cancellationToken
        )
        {
            var shared = new List<Diagnostic>();
            foreach (var diagnostic in diagnostics)
            {
                var linked = context
                    .Solution.GetDocument(diagnostic.Location.SourceTree)
                    ?.GetLinkedDocumentIds()
                    ?? [];
                var everywhere = true;
                foreach (var id in linked)
                    everywhere =
                        everywhere
                        && await ReportsAsync(id, diagnostic, cancellationToken)
                            .ConfigureAwait(false);
                if (everywhere)
                    shared.Add(diagnostic);
            }

            return shared;
        }

        /// <summary>同じ file を持つ文書での同じ診断の有無の判定</summary>
        /// <param name="id">同じ file を持つ文書</param>
        /// <param name="diagnostic">診断</param>
        /// <param name="cancellationToken">取消の token</param>
        /// <returns>同じ位置に同じ診断が出るか位置が条件付きの compile で除いた text の中なら true</returns>
        private async Task<bool> ReportsAsync(
            DocumentId id,
            Diagnostic diagnostic,
            CancellationToken cancellationToken
        )
        {
            var document = context.Solution.GetDocument(id)!;
            var start = diagnostic.Location.SourceSpan.Start;
            var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
            if (root!.FindToken(start).SpanStart != start)
                return true;

            if (!_reported.TryGetValue(id, out var reported))
            {
                var found = await context
                    .GetDocumentDiagnosticsAsync(document)
                    .ConfigureAwait(false);
                _reported[id] = reported = [
                    .. found.Select(other => (other.Id, other.Location.SourceSpan.Start)),
                ];
            }

            return reported.Contains((diagnostic.Id, start));
        }
    }
}
