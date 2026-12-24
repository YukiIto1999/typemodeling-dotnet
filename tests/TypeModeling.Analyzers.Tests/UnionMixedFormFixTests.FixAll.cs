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
using TypeModeling.CodeFixes.Union;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>TYPMOD304 の code fix の FixAll による混在の型の書き換え</summary>
public sealed partial class UnionMixedFormFixTests
{
    /// <summary>partial コンストラクタと partial void Case の case を二つの文書の partial の宣言に分けた混在の Pet</summary>
    private static readonly string[] SplitMixedSources =
    [
        Declarations
            + """
                [Union]
                public readonly partial struct Pet
                {
                    [ConstructorOnly]
                    public partial Pet(Cat value);
                }
                """,
        """
        namespace Probe;

        public readonly partial struct Pet
        {
            [Traced]
            partial void Case(Dog value);

            public partial Pet(Bird value);
        }
        """,
    ];

    /// <summary>二つの文書の partial の宣言に分けた混在の型の FixAll による全ての case の宣言の書き換え
    /// 一つだけの Value と全ての case 型の公開のコンストラクタと変換と属性</summary>
    /// <param name="scope">FixAll の範囲</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments(FixAllScope.Project)]
    [Arguments(FixAllScope.Solution)]
    public async Task Fix_all_rewrites_every_partial_declaration_of_a_mixed_type(FixAllScope scope)
    {
        using var workspace = new AdhocWorkspace();
        var project = workspace
            .CurrentSolution.AddProject("Probe", "Probe", LanguageNames.CSharp)
            .WithCompilationOptions(Probe.CompilationOptions)
            .WithParseOptions(Probe.ParseOptions)
            .WithMetadataReferences(Probe.References);
        foreach (var (text, index) in SplitMixedSources.Select((text, index) => (text, index)))
            project = project
                .AddDocument($"case{index}.cs", SourceText.From(text), filePath: $"case{index}.cs")
                .Project;

        var diagnostics = await Retired(project);
        var changed = await ApplyFixAll(project, diagnostics, scope);
        var generated = await Generated(changed);
        var pet = generated.GetTypeByMetadataName("Probe.Pet")!;

        await Assert.That(diagnostics.Length).IsEqualTo(2);
        await Assert.That(await Retired(changed)).IsEmpty();
        await Assert
            .That(
                generated
                    .GetDiagnostics()
                    .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                    .Select(diagnostic => diagnostic.ToString())
            )
            .IsEmpty();
        await Assert
            .That(
                pet.InstanceConstructors.Where(constructor =>
                        constructor
                            is { DeclaredAccessibility: Accessibility.Public, Parameters.Length: 1 }
                    )
                    .Select(constructor => constructor.Parameters[0].Type.Name)
            )
            .IsEquivalentTo(["Cat", "Dog", "Bird"]);
        await Assert
            .That(
                pet.GetMembers(WellKnownMemberNames.ImplicitConversionName)
                    .OfType<IMethodSymbol>()
                    .Select(conversion => conversion.Parameters[0].Type.Name)
            )
            .IsEquivalentTo(["Cat", "Dog", "Bird"]);
        await Assert.That(pet.GetMembers("Value").Length).IsEqualTo(1);
        await Assert.That(AttributesOf(pet, "Cat")).IsEquivalentTo(["ConstructorOnlyAttribute"]);
        await Assert.That(AttributesOf(pet, "Dog")).IsEquivalentTo(["TracedAttribute"]);
    }

    /// <summary>先に求めた診断を渡した FixAll による書き換え</summary>
    /// <param name="project">書き換える project</param>
    /// <param name="diagnostics">直す診断</param>
    /// <param name="scope">FixAll の範囲</param>
    /// <returns>書き換えた project</returns>
    private static async Task<Project> ApplyFixAll(
        Project project,
        ImmutableArray<Diagnostic> diagnostics,
        FixAllScope scope
    )
    {
        var provider = new MigrateUnionPartialConstructorFormFix();
        var context = new FixAllContext(
            project.Documents.First(),
            provider,
            scope,
            SpecifiedFixes.MigrateUnionPartialConstructorForm.Id,
            provider.FixableDiagnosticIds,
            new FixedDiagnostics(diagnostics),
            CancellationToken.None
        );
        var operations = await (
            await provider.GetFixAllProvider().GetFixAsync(context)
        )!.GetOperationsAsync(CancellationToken.None);
        return operations
            .OfType<ApplyChangesOperation>()
            .Single()
            .ChangedSolution.GetProject(project.Id)!;
    }

    /// <summary>project の generator を通した TYPMOD304 の診断</summary>
    private static async Task<ImmutableArray<Diagnostic>> Retired(Project project) =>
        (
            await (await Generated(project))
                .WithAnalyzers(Probe.Analyzers)
                .GetAnalyzerDiagnosticsAsync()
        )
            .Where(diagnostic => diagnostic.Id == "TYPMOD304")
            .ToImmutableArray();

    /// <summary>project の generator を通した compilation</summary>
    private static async Task<Compilation> Generated(Project project)
    {
        CSharpGeneratorDriver
            .Create(Probe.Generators, parseOptions: Probe.ParseOptions)
            .RunGeneratorsAndUpdateCompilation(
                (await project.GetCompilationAsync())!,
                out var generated,
                out _
            );
        return generated;
    }

    /// <summary>FixAll に渡す先に求めた診断</summary>
    private sealed class FixedDiagnostics(ImmutableArray<Diagnostic> diagnostics)
        : FixAllContext.DiagnosticProvider
    {
        public override Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(
            Project project,
            CancellationToken cancellationToken
        ) => Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);

        public override Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(
            Document document,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                diagnostics.Where(diagnostic =>
                    diagnostic.Location.SourceTree?.FilePath == document.FilePath
                )
            );

        public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(
            Project project,
            CancellationToken cancellationToken
        ) => Task.FromResult(Enumerable.Empty<Diagnostic>());
    }
}
