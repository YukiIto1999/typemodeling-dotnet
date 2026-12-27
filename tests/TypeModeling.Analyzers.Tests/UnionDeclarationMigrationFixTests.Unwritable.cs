using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.Migration;

namespace TypeModeling.Analyzers.Tests;

/// <summary>is の式に書けない位置の HasValue と TryGetValue の利用の保持</summary>
public sealed partial class UnionDeclarationMigrationFixTests
{
    /// <summary>is の式に置き換えると compile できない位置の HasValue の利用の保持</summary>
    /// <param name="member">利用を持つ member</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments("static bool F(Owner? owner) => owner?.Pet.HasValue == true;")]
    [Arguments("static bool F(Owner? owner) => owner?.Pet.HasValue ?? false;")]
    [Arguments("static bool F(Owner? owner) => owner?.Pet.HasValue.Equals(true) == true;")]
    [Arguments("static bool F(Owner[]? owners) => owners?[0].Pet.HasValue == true;")]
    [Arguments("static bool F(Pet? pet) => pet?.HasValue == true;")]
    [Arguments("static bool F(Owner owner) => owner is { Pet.HasValue: true };")]
    [Arguments("static bool F(Owner owner) => owner is { Pet: { HasValue: true } };")]
    [Arguments("static Expression<Func<Pet, bool>> F() => pet => pet.HasValue;")]
    [Arguments("static Expression<Func<Pet, Func<bool>>> F() => pet => () => !pet.HasValue;")]
    [Arguments("static int F(Pet pet) => nameof(pet.HasValue).Length;")]
    [Arguments("static unsafe bool F(Pet* pet) => pet->HasValue;")]
    [Arguments("/// <see cref=\"Pet.HasValue\"/>\n    static void F() { }")]
    public async Task HasValue_that_no_pattern_can_replace_keeps_its_member(string member)
    {
        await VerifyKept(member, "public bool HasValue => Value is not null;");
    }

    /// <summary>is の式に置き換えると compile できない位置の TryGetValue の利用の保持</summary>
    /// <param name="member">利用を持つ member</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments("static bool F(Owner? owner) => owner?.Pet.TryGetValue(out Cat? _) == true;")]
    [Arguments("static bool F(Pet? pet) => pet?.TryGetValue(out Cat? _) == true;")]
    [Arguments("static unsafe bool F(Pet* pet) => pet->TryGetValue(out Cat? _);")]
    [Arguments("static void F(Pet pet) { pet.TryGetValue(out Cat? _); }")]
    [Arguments("static bool F(Pet pet, Cat? cat) => pet.TryGetValue(out cat);")]
    public async Task TryGetValue_that_no_pattern_can_replace_keeps_its_member(string member)
    {
        await VerifyKept(member, "public bool TryGetValue(out Cat? value)");
    }

    /// <summary>組の case の TryGetValue の利用の保持
    /// 理由: 組の型を書ける型の pattern の無さ</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task TryGetValue_of_a_tuple_case_keeps_its_member()
    {
        await VerifyKept(
            "static bool F(Pet pet) => pet.TryGetValue(out (int Age, string Name) _);",
            "public bool TryGetValue(out (int Age, string Name) value)"
        );
    }

    /// <summary>C# 15 より前の版の project の利用の保持
    /// 理由: union への照合の無い版</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Reads_in_a_project_of_an_older_language_version_keep_their_member()
    {
        const string use = """
            namespace Consumer;

            public static class Use
            {
                public static bool Holds(Probe.Pet pet) =>
                    pet.HasValue && pet.TryGetValue(out Probe.Cat? _);
            }
            """;
        using var workspace = new AdhocWorkspace();
        var (solution, ids) = Create(workspace.CurrentSolution, [Cases, Boxing]);
        var consumer = ProjectId.CreateNewId("Consumer");
        var document = DocumentId.CreateNewId(consumer, "use.cs");
        solution = solution
            .AddProject(
                ProjectInfo.Create(
                    consumer,
                    VersionStamp.Default,
                    "Consumer",
                    "Consumer",
                    LanguageNames.CSharp,
                    compilationOptions: solution.Projects.Single().CompilationOptions,
                    parseOptions: Preview.WithLanguageVersion(LanguageVersion.CSharp14),
                    projectReferences: [new ProjectReference(ids[0].ProjectId)],
                    metadataReferences: CompilationReferences.Platform
                )
            )
            .AddDocument(document, "use.cs", SourceText.From(use), filePath: "use.cs");
        var compilation = await solution.GetProject(ids[0].ProjectId)!.GetCompilationAsync();
        var reported = await compilation!
            .WithAnalyzers([new UnionDeclarationMigratableAnalyzer()], new AnalyzerOptions([]))
            .GetAnalyzerDiagnosticsAsync();

        var migrated = await Migrate(solution, reported.Single());

        await Assert
            .That((await migrated.GetDocument(document)!.GetTextAsync()).ToString())
            .IsEqualTo(use);
        await Assert
            .That(
                (await migrated.GetProject(consumer)!.GetCompilationAsync())!
                    .GetDiagnostics()
                    .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
            )
            .IsEmpty();
    }

    /// <summary>利用の文書の無変更と宣言への member の記述と error の無さの照合</summary>
    /// <param name="member">利用を持つ member</param>
    /// <param name="kept">宣言に残る member の一行</param>
    /// <returns>照合の完了</returns>
    private static async Task VerifyKept(string member, string kept)
    {
        var use = $$"""
            #pragma warning disable CS8500
            using System;
            using System.Linq.Expressions;

            namespace Probe;

            public sealed record Owner(Pet Pet);

            public static class Use
            {
                {{member}}
            }
            """;
        using var workspace = new AdhocWorkspace();
        var (solution, ids) = Create(workspace.CurrentSolution, [Cases, Boxing, use]);
        var migrated = await Migrate(solution, (await Reported(solution)).Single());

        await Assert
            .That((await migrated.GetDocument(ids[2])!.GetTextAsync()).ToString())
            .IsEqualTo(use);
        await Assert
            .That((await migrated.GetDocument(ids[1])!.GetTextAsync()).ToString())
            .Contains(kept);
        await Assert.That(await Problems(migrated)).IsEmpty();
    }
}
