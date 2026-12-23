using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using TypeModeling.Analyzers.Diagnostics.Migration;
using TypeModeling.Analyzers.Generation.Union;

namespace TypeModeling.Analyzers.Tests;

/// <summary>TYPMOD301 の照合の workspace と報告の収集</summary>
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
                    nullableContextOptions: NullableContextOptions.Enable
                ),
                parseOptions: Preview,
                metadataReferences: CompilationReferences.Platform,
                analyzerReferences:
                [
                    new GeneratorReference([new UnionGenerator().AsSourceGenerator()]),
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
        return [.. diagnostics.Where(diagnostic => diagnostic.Id == "TYPMOD301")];
    }

    /// <summary>generator だけを project に渡す analyzer の参照</summary>
    /// <param name="generators">generator</param>
    private sealed class GeneratorReference(ImmutableArray<ISourceGenerator> generators)
        : AnalyzerReference
    {
        public override string? FullPath => null;

        public override string Display => "TypeModeling";

        public override object Id => this;

        public override ImmutableArray<DiagnosticAnalyzer> GetAnalyzers(string language) => [];

        public override ImmutableArray<DiagnosticAnalyzer> GetAnalyzersForAllLanguages() => [];

        public override ImmutableArray<ISourceGenerator> GetGenerators(string language) =>
            generators;

        public override ImmutableArray<ISourceGenerator> GetGeneratorsForAllLanguages() =>
            generators;
    }
}
