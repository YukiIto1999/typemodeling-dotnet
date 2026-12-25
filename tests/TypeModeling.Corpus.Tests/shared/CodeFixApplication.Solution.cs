using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace TypeModeling.Corpus.Tests;

/// <summary>code fix を適用する solution の組み立て</summary>
internal static partial class CodeFixApplication
{
    private static (Solution Solution, Documents Documents) Create(
        Solution solution,
        FixSources sources,
        FixEnvironment environment
    )
    {
        var probe = ProjectId.CreateNewId("Probe");
        var probeDocument = DocumentId.CreateNewId(probe, "case.cs");
        DocumentId? libraryDocument = null;
        var references = new List<ProjectReference>();
        var generators = new GeneratorReference(environment.Generators);
        if (sources.Library is not null)
        {
            var library = ProjectId.CreateNewId("Library");
            libraryDocument = DocumentId.CreateNewId(library, "library.cs");
            solution = solution
                .AddProject(Project(library, "Library", environment, [], generators))
                .AddDocument(
                    libraryDocument,
                    "library.cs",
                    SourceText.From(sources.Library),
                    filePath: "library.cs"
                );
            references.Add(new ProjectReference(library));
        }

        solution = solution
            .AddProject(Project(probe, "Probe", environment, references, generators))
            .AddDocument(
                probeDocument,
                "case.cs",
                SourceText.From(sources.Source),
                filePath: "case.cs"
            );
        return (solution, new Documents(probeDocument, libraryDocument));
    }

    private static ProjectInfo Project(
        ProjectId id,
        string name,
        FixEnvironment environment,
        IEnumerable<ProjectReference> references,
        AnalyzerReference generators
    ) =>
        ProjectInfo.Create(
            id,
            VersionStamp.Default,
            name,
            name,
            LanguageNames.CSharp,
            compilationOptions: environment.CompilationOptions,
            parseOptions: environment.ParseOptions,
            projectReferences: references,
            metadataReferences: environment.References,
            analyzerReferences: [generators]
        );

    /// <summary>主の文書と参照する project の文書</summary>
    private sealed record Documents(DocumentId Probe, DocumentId? Library)
    {
        /// <summary>
        /// 診断を探す順
        /// 参照される側からの順
        /// </summary>
        public IEnumerable<DocumentId> All => Library is null ? [Probe] : [Library, Probe];
    }

    /// <summary>generator だけを project に渡す analyzer の参照</summary>
    /// <param name="generators">generator</param>
    internal sealed class GeneratorReference(ImmutableArray<ISourceGenerator> generators)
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
