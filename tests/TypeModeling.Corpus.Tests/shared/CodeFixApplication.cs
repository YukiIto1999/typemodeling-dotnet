using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>code fix を適用する solution の source</summary>
/// <param name="Source">主の project「Probe」の source</param>
/// <param name="Library">
/// 主の project が参照する project「Library」の source
/// 参照しないときの null
/// </param>
internal sealed record FixSources(string Source, string? Library);

/// <summary>code fix を適用する project の設定と使う generator・analyzer・code fix</summary>
/// <param name="ParseOptions">言語の版と preprocessor の記号</param>
/// <param name="CompilationOptions">compile の設定</param>
/// <param name="References">metadata の参照</param>
/// <param name="Generators">project の generator</param>
/// <param name="Analyzers">直す診断を出す analyzer</param>
/// <param name="Providers">code fix</param>
internal sealed record FixEnvironment(
    CSharpParseOptions ParseOptions,
    CSharpCompilationOptions CompilationOptions,
    ImmutableArray<MetadataReference> References,
    ImmutableArray<ISourceGenerator> Generators,
    ImmutableArray<DiagnosticAnalyzer> Analyzers,
    ImmutableArray<CodeFixProvider> Providers
);

/// <summary>仕様の code fix の直す診断が尽きるまでの一つずつの適用</summary>
/// <remarks>
/// IDE と dotnet format と同じ workspace の文書への analyzer の診断の要求
/// code fix が登録した code action のうち equivalence key が仕様の ID のものの適用
/// code action の題と仕様の題の一致の要求
/// </remarks>
internal static partial class CodeFixApplication
{
    /// <summary>
    /// 適用の回数の上限
    /// 尽きない書き換えの停止
    /// </summary>
    private const int MaximumRounds = 64;

    /// <summary>code fix を診断が尽きるまで適用した source</summary>
    /// <param name="sources">直す前の source</param>
    /// <param name="fix">適用する仕様の code fix</param>
    /// <param name="environment">project の設定</param>
    /// <returns>直した source か直せない理由</returns>
    public static async Task<(FixSources? Fixed, string? Failure)> Apply(
        FixSources sources,
        CodeFixSpec fix,
        FixEnvironment environment
    )
    {
        using var workspace = new AdhocWorkspace();
        var (solution, documents) = Create(workspace.CurrentSolution, sources, environment);
        var ids = Ids(fix);
        for (var round = 0; round < MaximumRounds; round++)
        {
            if (
                await Reported(solution, documents, ids, environment.Analyzers)
                    .ConfigureAwait(false)
                is not [var (document, diagnostic), ..]
            )
            {
                return round == 0
                    ? (null, $"{string.Join(" か ", ids)} の診断が出ない")
                    : (await Texts(solution, documents).ConfigureAwait(false), null);
            }

            var actions = await Actions(document, diagnostic, environment.Providers)
                .ConfigureAwait(false);
            if (actions.FirstOrDefault(action => action.EquivalenceKey == fix.Id) is not { } chosen)
            {
                return (
                    null,
                    $"{diagnostic.Id}({diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)})に {fix.Id} を提示しない。提示: [{string.Join(", ", actions.Select(action => action.EquivalenceKey))}]"
                );
            }

            if (chosen.Title != fix.Title)
            {
                return (null, $"{fix.Id} の題が「{chosen.Title}」。仕様は「{fix.Title}」");
            }

            var operations = await chosen
                .GetOperationsAsync(CancellationToken.None)
                .ConfigureAwait(false);
            solution = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
        }

        return (
            null,
            $"{MaximumRounds} 回の適用で {string.Join(" か ", ids)} の診断が尽きない。最後の source:\n{(await Texts(solution, documents).ConfigureAwait(false)).Source}"
        );
    }

    /// <summary>直す前の source に code fix が直す診断が出る箇所</summary>
    /// <param name="sources">source</param>
    /// <param name="fix">仕様の code fix</param>
    /// <param name="environment">project の設定</param>
    /// <returns>
    /// 診断の本文
    /// 参照される側の文書からの順と文書の中の位置の順
    /// </returns>
    public static async Task<IReadOnlyList<string>> Reported(
        FixSources sources,
        CodeFixSpec fix,
        FixEnvironment environment
    )
    {
        using var workspace = new AdhocWorkspace();
        var (solution, documents) = Create(workspace.CurrentSolution, sources, environment);
        var reported = await Reported(solution, documents, Ids(fix), environment.Analyzers)
            .ConfigureAwait(false);
        return
        [
            .. reported.Select(found =>
                $"{found.Diagnostic.Id}: {found.Diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}"
            ),
        ];
    }

    private static HashSet<string> Ids(CodeFixSpec fix) =>
        fix.Fixes.Select(diagnostic => diagnostic.Id).ToHashSet(StringComparer.Ordinal);

    private static async Task<List<(Document Document, Diagnostic Diagnostic)>> Reported(
        Solution solution,
        Documents documents,
        HashSet<string> ids,
        ImmutableArray<DiagnosticAnalyzer> analyzers
    )
    {
        var reported = new List<(Document, Diagnostic)>();
        foreach (var id in documents.All)
        {
            var document = solution.GetDocument(id)!;
            var tree = await document.GetSyntaxTreeAsync().ConfigureAwait(false);
            var compilation = await document.Project.GetCompilationAsync().ConfigureAwait(false);
            var diagnostics = await compilation!
                .WithAnalyzers(analyzers, new AnalyzerOptions([]))
                .GetAnalyzerDiagnosticsAsync()
                .ConfigureAwait(false);
            reported.AddRange(
                diagnostics
                    .Where(diagnostic =>
                        ids.Contains(diagnostic.Id) && diagnostic.Location.SourceTree == tree
                    )
                    .OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start)
                    .Select(diagnostic => (document, diagnostic))
            );
        }

        return reported;
    }

    private static async Task<IReadOnlyList<CodeAction>> Actions(
        Document document,
        Diagnostic diagnostic,
        ImmutableArray<CodeFixProvider> providers
    )
    {
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(
            document,
            diagnostic,
            (action, _) => actions.Add(action),
            CancellationToken.None
        );
        foreach (
            var provider in providers.Where(provider =>
                provider.FixableDiagnosticIds.Contains(diagnostic.Id)
            )
        )
        {
            await provider.RegisterCodeFixesAsync(context).ConfigureAwait(false);
        }

        return actions;
    }

    private static async Task<FixSources> Texts(Solution solution, Documents documents)
    {
        var source = await solution
            .GetDocument(documents.Probe)!
            .GetTextAsync()
            .ConfigureAwait(false);
        var library = documents.Library is null
            ? null
            : await solution.GetDocument(documents.Library)!.GetTextAsync().ConfigureAwait(false);
        return new(source.ToString(), library?.ToString());
    }
}
