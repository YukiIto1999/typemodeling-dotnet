using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using TypeModeling.Analyzers.Generation.Union;
using TypeModeling.CodeFixes.Union;
using TypeModeling.Corpus.Tests;

namespace TypeModeling.Analyzers.Tests;

/// <summary>dotnet format と同じ診断の ID ごとの探し直しと solution の範囲の FixAll の適用</summary>
public sealed partial class MigrationCommandTests
{
    private static readonly ImmutableArray<DiagnosticAnalyzer> Analyzers =
        Instances<DiagnosticAnalyzer>(typeof(UnionGenerator));

    private static readonly ImmutableArray<CodeFixProvider> Providers = Instances<CodeFixProvider>(
        typeof(MigrateUnionDeclarationFix)
    );

    /// <summary>診断の ID を順に直した結果</summary>
    /// <param name="sources">文書ごとの source</param>
    /// <param name="ids">直す診断の ID</param>
    /// <param name="versions">全ての source を同じ file として持つ project ごとの言語の版</param>
    /// <returns>project と文書の順の書き換えた source と error と warning と残る診断</returns>
    private static async Task<(
        string[] Sources,
        IEnumerable<string> Problems,
        IEnumerable<string> Remaining
    )> RunAsync(string[] sources, string[] ids, params LanguageVersion[] versions)
    {
        using var workspace = new AdhocWorkspace();
        var solution = workspace.CurrentSolution;
        var documents = new List<DocumentId>();
        foreach (var version in versions)
        {
            var project = solution
                .AddProject($"Probe({version})", "Probe", LanguageNames.CSharp)
                .WithParseOptions(new CSharpParseOptions(version))
                .WithCompilationOptions(
                    new CSharpCompilationOptions(
                        OutputKind.DynamicallyLinkedLibrary,
                        nullableContextOptions: NullableContextOptions.Enable
                    )
                )
                .WithMetadataReferences(CompilationReferences.Platform)
                .AddAnalyzerReference(
                    new CodeFixApplication.GeneratorReference([
                        .. Instances<IIncrementalGenerator>(typeof(UnionGenerator))
                            .Select(generator => generator.AsSourceGenerator()),
                    ])
                );
            solution = project.Solution;
            for (var index = 0; index < sources.Length; index++)
            {
                var id = DocumentId.CreateNewId(project.Id);
                solution = solution.AddDocument(
                    id,
                    $"part{index}.cs",
                    SourceText.From(sources[index]),
                    filePath: $"part{index}.cs"
                );
                documents.Add(id);
            }
        }

        foreach (var id in ids)
            solution = await FixAsync(solution, id);

        var texts = new List<string>();
        foreach (var document in documents)
            texts.Add((await solution.GetDocument(document)!.GetTextAsync()).ToString());

        var problems = new List<string>();
        foreach (var project in solution.Projects)
            problems.AddRange(
                (await project.GetCompilationAsync())!
                    .GetDiagnostics()
                    .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
                    .Select(problem => problem.ToString())
            );

        return (
            [.. texts],
            problems,
            (await Reported(solution))
                .SelectMany(reported => reported.Value)
                .Where(diagnostic => ids.Contains(diagnostic.Id, StringComparer.Ordinal))
                .Select(diagnostic => diagnostic.ToString())
        );
    }

    /// <summary>一つの ID の全ての診断を solution の範囲の FixAll で直した solution</summary>
    /// <param name="solution">直す前の solution</param>
    /// <param name="id">直す診断の ID</param>
    /// <returns>直した solution</returns>
    private static async Task<Solution> FixAsync(Solution solution, string id)
    {
        var reported = (await Reported(solution)).ToImmutableDictionary(
            project => project.Key,
            project => project.Value.RemoveAll(diagnostic => diagnostic.Id != id)
        );
        if (reported.Values.SelectMany(found => found).FirstOrDefault() is not { } first)
            return solution;

        var provider = Providers.Single(fix =>
            fix.FixableDiagnosticIds.Contains(id, StringComparer.Ordinal)
        );
        var document = solution.GetDocument(first.Location.SourceTree)!;
        var actions = new List<CodeAction>();
        await provider.RegisterCodeFixesAsync(
            new CodeFixContext(
                document,
                first,
                (action, _) => actions.Add(action),
                CancellationToken.None
            )
        );
        var fixedAll = await provider
            .GetFixAllProvider()!
            .GetFixAsync(
                new FixAllContext(
                    document,
                    provider,
                    FixAllScope.Solution,
                    actions.Single().EquivalenceKey!,
                    [id],
                    new Reports(reported),
                    CancellationToken.None
                )
            );
        if (fixedAll is null)
            return solution;

        var operations = await fixedAll.GetOperationsAsync(CancellationToken.None);
        return operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
    }

    /// <summary>solution の generator を通した project ごとの analyzer の診断</summary>
    /// <param name="solution">solution</param>
    /// <returns>project ごとの診断</returns>
    private static async Task<Dictionary<ProjectId, ImmutableArray<Diagnostic>>> Reported(
        Solution solution
    )
    {
        var reported = new Dictionary<ProjectId, ImmutableArray<Diagnostic>>();
        foreach (var project in solution.Projects)
            reported[project.Id] = await (await project.GetCompilationAsync())!
                .WithAnalyzers(Analyzers, new AnalyzerOptions([]))
                .GetAnalyzerDiagnosticsAsync();
        return reported;
    }

    /// <summary>assembly の公開する型のうち引数なしで作れるものの instance</summary>
    /// <typeparam name="T">基底の型</typeparam>
    /// <param name="marker">assembly の型</param>
    /// <returns>instance</returns>
    private static ImmutableArray<T> Instances<T>(Type marker) =>
        [
            .. marker
                .Assembly.GetTypes()
                .Where(type => !type.IsAbstract && typeof(T).IsAssignableFrom(type))
                .Select(type => (T)Activator.CreateInstance(type)!),
        ];

    /// <summary>FixAll に渡す先に求めた診断</summary>
    /// <param name="reported">project ごとの診断</param>
    private sealed class Reports(
        ImmutableDictionary<ProjectId, ImmutableArray<Diagnostic>> reported
    ) : FixAllContext.DiagnosticProvider
    {
        public override Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(
            Project project,
            CancellationToken cancellationToken
        ) => Task.FromResult<IEnumerable<Diagnostic>>(reported[project.Id]);

        public override Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(
            Document document,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                reported[document.Project.Id]
                    .Where(diagnostic =>
                        diagnostic.Location.SourceTree?.FilePath == document.FilePath
                    )
            );

        public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(
            Project project,
            CancellationToken cancellationToken
        ) => Task.FromResult(Enumerable.Empty<Diagnostic>());
    }
}
