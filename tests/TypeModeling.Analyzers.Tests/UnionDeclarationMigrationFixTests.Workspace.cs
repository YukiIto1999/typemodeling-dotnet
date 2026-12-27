using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using TypeModeling.Analyzers.Diagnostics.Migration;
using TypeModeling.Analyzers.Generation.Union;
using TypeModeling.CodeFixes.Union;
using TypeModeling.Corpus.Tests;

namespace TypeModeling.Analyzers.Tests;

/// <summary>union 宣言への書き換えの workspace と報告の収集と書き換え</summary>
public sealed partial class UnionDeclarationMigrationFixTests
{
    private static (Solution Solution, ImmutableArray<DocumentId> Documents) Create(
        Solution solution,
        string[] sources
    )
    {
        var project = ProjectId.CreateNewId("Probe");
        solution = solution.AddProject(
            ProjectInfo.Create(
                project,
                VersionStamp.Default,
                "Probe",
                "Probe",
                LanguageNames.CSharp,
                compilationOptions: new CSharpCompilationOptions(
                    OutputKind.DynamicallyLinkedLibrary,
                    allowUnsafe: true,
                    nullableContextOptions: NullableContextOptions.Enable
                ),
                parseOptions: Preview,
                metadataReferences: CompilationReferences.Platform,
                analyzerReferences:
                [
                    new CodeFixApplication.GeneratorReference([
                        new UnionGenerator().AsSourceGenerator(),
                    ]),
                ]
            )
        );
        var ids = sources
            .Select((_, index) => DocumentId.CreateNewId(project, $"part{index}.cs"))
            .ToImmutableArray();
        for (var index = 0; index < sources.Length; index++)
            solution = solution.AddDocument(
                ids[index],
                $"part{index}.cs",
                SourceText.From(sources[index]),
                filePath: $"part{index}.cs"
            );

        return (solution, ids);
    }

    private static async Task<IReadOnlyList<Diagnostic>> Reported(Solution solution)
    {
        var compilation = await solution.Projects.Single().GetCompilationAsync();
        var diagnostics = await compilation!
            .WithAnalyzers([new UnionDeclarationMigratableAnalyzer()], new AnalyzerOptions([]))
            .GetAnalyzerDiagnosticsAsync();
        return diagnostics;
    }

    /// <summary>報告の code fix を当てた solution</summary>
    /// <param name="solution">報告のある solution</param>
    /// <param name="reported">報告</param>
    /// <returns>書き換えた solution</returns>
    private static async Task<Solution> Migrate(Solution solution, Diagnostic reported)
    {
        var actions = new List<CodeAction>();
        await new MigrateUnionDeclarationFix().RegisterCodeFixesAsync(
            new CodeFixContext(
                solution.GetDocument(reported.Location.SourceTree)!,
                reported,
                (action, _) => actions.Add(action),
                CancellationToken.None
            )
        );
        var operations = await actions.Single().GetOperationsAsync(CancellationToken.None);
        return operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
    }

    /// <summary>書き換えた solution の error と warning</summary>
    /// <param name="solution">書き換えた solution</param>
    /// <returns>診断の文字列</returns>
    private static async Task<IEnumerable<string>> Problems(Solution solution)
    {
        var compilation = await solution.Projects.Single().GetCompilationAsync();
        return compilation!
            .GetDiagnostics()
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
            .Select(problem => problem.ToString());
    }
}
