using System.Collections.Immutable;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.CaseShape;
using TypeModeling.Analyzers.Diagnostics.Derivation;
using TypeModeling.Analyzers.Generation.Derivation;
using TypeModeling.Analyzers.Generation.Union;
using TypeModeling.CodeFixes.Derivation;
using TypeModeling.Corpus.Tests;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>TYPMOD031 と TYPMOD057 の code fix による列を要素で比べる Equals と GetHashCode
/// 対象: 参照で比べる member が列だけの型</summary>
public sealed partial class AddSequenceEqualityFixTests
{
    private static readonly ImmutableArray<MetadataReference> References =
    [
        .. CompilationReferences.Platform,
        MetadataReference.CreateFromFile(
            typeof(TypeModeling.Domain.EquatableAttribute).Assembly.Location
        ),
    ];

    /// <summary>書いた等価の検査
    /// 期待と違う比較があるときのその比較の名前の戻り値</summary>
    private const string Check = """

        public static class Check
        {
            public static string Run()
            {
                var failures = new System.Collections.Generic.List<string>();
                foreach (var (name, actual, expected) in Cases.All())
                {
                    if (actual != expected)
                        failures.Add(name);
                }

                return string.Join(",", failures);
            }
        }
        """;

    /// <summary>書かない型: 参照で比べる列でない member・参照で比べる要素の列・利用者の GetHashCode を持つ型</summary>
    /// <param name="declaration">診断が出る record</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments("public sealed record Tagged(Tag Label, int[] Points) : Shape;")]
    [Arguments("public sealed record Grid(int[][] Rows) : Shape;")]
    [Arguments("public sealed record Labels(List<Tag> Items) : Shape;")]
    [Arguments(
        "public sealed record Hashed(int[] Points) : Shape { public override int GetHashCode() => 0; }"
    )]
    public async Task Fix_is_not_offered_when_structure_is_unknown(string declaration)
    {
        var source = $$"""
            using System.Collections.Generic;
            using TypeModeling.Domain;

            public sealed class Tag { }

            [Closed]
            public abstract record Shape;

            {{declaration}}
            """;

        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(source, null),
            SpecifiedFixes.AddSequenceEquality,
            Environment(LanguageVersion.CSharp14)
        );

        await Assert.That(migrated).IsNull();
        await Assert.That(failure).Contains("に TypeModeling.AddSequenceEquality を提示しない");
    }

    /// <summary>警告を error にした診断を出す analyzer と generator の設定</summary>
    private static FixEnvironment Environment(LanguageVersion version) =>
        new(
            new CSharpParseOptions(version),
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable,
                generalDiagnosticOption: ReportDiagnostic.Error
            ),
            References,
            [
                new UnionGenerator().AsSourceGenerator(),
                new DerivationGenerator().AsSourceGenerator(),
            ],
            [new CaseShapeAnalyzer(), new DerivationAnalyzer()],
            [new AddSequenceEqualityFix()]
        );

    /// <summary>code fix を診断が尽きるまで適用した source</summary>
    private static async Task<string> Fix(string source, FixEnvironment environment)
    {
        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(source, null),
            SpecifiedFixes.AddSequenceEquality,
            environment
        );
        if (failure is not null)
            throw new InvalidOperationException(failure);

        return migrated!.Source;
    }

    /// <summary>直した source を警告なしで compile して実行したときの期待と違った比較の名前</summary>
    private static string Failures(string source, FixEnvironment environment)
    {
        var errors = FixCompilation.Errors(environment, new FixSources(source, null));
        if (errors.Length > 0)
            return string.Join("\n", errors);

        var compilation = CSharpCompilation.Create(
            "Probe",
            [CSharpSyntaxTree.ParseText(source, environment.ParseOptions)],
            environment.References,
            environment.CompilationOptions
        );
        CSharpGeneratorDriver
            .Create(environment.Generators, parseOptions: environment.ParseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var generated, out _);
        using var image = new MemoryStream();
        var emitted = generated.Emit(image);
        if (!emitted.Success)
            return string.Join("\n", emitted.Diagnostics);

        image.Position = 0;
        var context = new AssemblyLoadContext("sequence-equality", isCollectible: true);
        try
        {
            var check = context.LoadFromStream(image).GetType("Check")!.GetMethod("Run")!;
            return (string)check.Invoke(null, null)!;
        }
        finally
        {
            context.Unload();
        }
    }
}
