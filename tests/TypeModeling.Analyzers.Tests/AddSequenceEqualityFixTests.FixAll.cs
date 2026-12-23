using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.CodeFixes.Derivation;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>FixAll による型ごとに一組の Equals と GetHashCode</summary>
public sealed partial class AddSequenceEqualityFixTests
{
    /// <summary>一つの宣言の二つの record の member ごとの診断</summary>
    private static readonly string[] RecordsInOneDocument =
    [
        """
        using TypeModeling.Domain;

        [Closed]
        public abstract record Shape;

        public sealed record Polygon(int[] Points, byte[] Colors) : Shape;

        public sealed record Route(long[] Steps, char[] Marks) : Shape { }
        """,
    ];

    /// <summary>一つの文書の二つの partial の宣言にそれぞれ列を持つ [Equatable] の class</summary>
    private static readonly string[] PartialsInOneDocument =
    [
        """
        using TypeModeling.Domain;

        [Equatable]
        public partial class Pair
        {
            public int[] Left { get; } = new int[0];
        }

        public partial class Pair
        {
            public int[] Right { get; } = new int[0];
        }
        """,
    ];

    /// <summary>二つの文書の partial の宣言にそれぞれ列を持つ [Equatable] の class と一つの宣言の class</summary>
    private static readonly string[] PartialsInTwoDocuments =
    [
        """
        using TypeModeling.Domain;

        [Equatable]
        public partial class Pair
        {
            public int[] Left { get; } = new int[0];

            public string[] Labels { get; } = new string[0];
        }
        """,
        """
        using TypeModeling.Domain;

        public partial class Pair
        {
            public int[] Right { get; } = new int[0];
        }

        [Equatable]
        public partial class Single
        {
            public byte[] Bytes { get; } = new byte[0];
        }
        """,
    ];

    /// <summary>FixAll の範囲の全ての文書を通した型ごとにちょうど一組の Equals と GetHashCode と直した project の compile
    /// 診断数・型数・partial の宣言数・文書数を分けた組</summary>
    /// <param name="layout">文書の組の名前</param>
    /// <param name="scope">FixAll の範囲</param>
    /// <param name="diagnosticCount">直す診断の数</param>
    /// <param name="types">等価を書く型の名前</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments(nameof(RecordsInOneDocument), FixAllScope.Document, 4, new[] { "Polygon", "Route" })]
    [Arguments(nameof(PartialsInOneDocument), FixAllScope.Document, 2, new[] { "Pair" })]
    [Arguments(nameof(PartialsInTwoDocuments), FixAllScope.Project, 4, new[] { "Pair", "Single" })]
    [Arguments(nameof(PartialsInTwoDocuments), FixAllScope.Solution, 4, new[] { "Pair", "Single" })]
    public async Task Fix_all_writes_one_equality_per_type(string layout, FixAllScope scope, int diagnosticCount, string[] types)
    {
        string[] sources = layout switch
        {
            nameof(RecordsInOneDocument) => RecordsInOneDocument,
            nameof(PartialsInOneDocument) => PartialsInOneDocument,
            _ => PartialsInTwoDocuments,
        };
        var environment = Environment(LanguageVersion.CSharp14);
        using var workspace = new AdhocWorkspace();
        var project = workspace.CurrentSolution.AddProject("Probe", "Probe", LanguageNames.CSharp)
            .WithCompilationOptions(environment.CompilationOptions)
            .WithParseOptions(environment.ParseOptions)
            .WithMetadataReferences(environment.References);
        var documents = new List<DocumentId>();
        foreach (var (source, index) in sources.Select((source, index) => (source, index)))
        {
            var document = project.AddDocument($"case{index}.cs", SourceText.From(source));
            documents.Add(document.Id);
            project = document.Project;
        }

        var compilation = (await project.GetCompilationAsync())!;
        var diagnostics = (await compilation.WithAnalyzers(environment.Analyzers).GetAnalyzerDiagnosticsAsync())
            .Where(diagnostic => diagnostic.Id is "TYPMOD031" or "TYPMOD057")
            .ToImmutableArray();
        var provider = new AddSequenceEqualityFix();
        var context = new FixAllContext(
            project.GetDocument(documents[0])!,
            provider,
            scope,
            SpecifiedFixes.AddSequenceEquality.Id,
            ["TYPMOD031", "TYPMOD057"],
            new FixedDiagnostics(diagnostics),
            CancellationToken.None);

        var action = (await provider.GetFixAllProvider().GetFixAsync(context))!;
        var operations = await action.GetOperationsAsync(CancellationToken.None);
        var changed = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution.GetProject(project.Id)!;
        var fixedCompilation = (await changed.GetCompilationAsync())!;
        CSharpGeneratorDriver.Create(environment.Generators, parseOptions: environment.ParseOptions)
            .RunGeneratorsAndUpdateCompilation(fixedCompilation, out var generated, out _);

        await Assert.That(diagnostics.Length).IsEqualTo(diagnosticCount);
        foreach (var type in types)
        {
            var symbol = generated.GetTypeByMetadataName(type)!;
            await Assert.That(symbol.GetMembers("Equals").OfType<IMethodSymbol>().Count(method => SymbolEqualityComparer.Default.Equals(method.Parameters.Single().Type, symbol) && !method.IsImplicitlyDeclared && IsInSource(method)))
                .IsEqualTo(1);
            await Assert.That(symbol.GetMembers("GetHashCode").Count(member => !member.IsImplicitlyDeclared && IsInSource(member))).IsEqualTo(1);
        }

        await Assert.That(generated.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.ToString())).IsEmpty();
    }

    /// <summary>利用者の文書にある member かの判定</summary>
    private static bool IsInSource(ISymbol member) =>
        member.DeclaringSyntaxReferences.Any(reference => reference.SyntaxTree.FilePath.StartsWith("case", StringComparison.Ordinal));

    /// <summary>FixAll に渡す先に求めた診断</summary>
    private sealed class FixedDiagnostics(ImmutableArray<Diagnostic> diagnostics) : FixAllContext.DiagnosticProvider
    {
        public override Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken) => Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);

        public override Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken) =>
            Task.FromResult(diagnostics.Where(diagnostic => diagnostic.Location.SourceTree?.FilePath == document.FilePath || diagnostic.Location.SourceTree?.FilePath == document.Name));

        public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken) => Task.FromResult<IEnumerable<Diagnostic>>([]);
    }
}
