using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.Migration;
using TypeModeling.Analyzers.Generation.Union;
using TypeModeling.CodeFixes.Union;
using TypeModeling.Corpus.Tests;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>member provider への cast の Value への照合の C# 15 の union の値への照合への移行</summary>
public sealed class UnionProviderMigrationTests
{
    private const string Declarations = """
        using System.Runtime.CompilerServices;

        [Union]
        public sealed class Outcome : Outcome.IUnionMembers
        {
            private Outcome(object? value) => Value = value;
            public object? Value { get; }
            public interface IUnionMembers
            {
                static Outcome Create(int value) => new Outcome(value);
                static Outcome Create(string value) => new Outcome(value);
                object? Value { get; }
            }
        }

        """;

    private static readonly FixEnvironment Preview = new(
        new CSharpParseOptions(LanguageVersion.Preview),
        new CSharpCompilationOptions(
            OutputKind.DynamicallyLinkedLibrary,
            nullableContextOptions: NullableContextOptions.Enable
        ),
        CompilationReferences.Platform,
        [new UnionGenerator().AsSourceGenerator()],
        [new UnionMatchingMigrationAnalyzer()],
        [new MigrateUnionMatchingFix()]
    );

    /// <summary>switch 式と組の要素の cast と括弧の除去</summary>
    /// <param name="before">移行前の照合</param>
    /// <param name="after">移行後の照合</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments(
        "((Outcome.IUnionMembers)outcome).Value switch { int n => n.ToString(), string s => s }",
        "outcome switch { int n => n.ToString(), string s => s }"
    )]
    [Arguments(
        "(((Outcome.IUnionMembers)outcome).Value, 1) is (int n, 1) ? n.ToString() : \"\"",
        "(outcome, 1) is (int n, 1) ? n.ToString() : \"\""
    )]
    public async Task Provider_cast_value_matching_migrates_to_union_matching(
        string before,
        string after
    )
    {
        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(Use(before), null),
            SpecifiedFixes.MigrateUnionMatching,
            Preview
        );

        await Assert.That(failure).IsNull();
        await Assert.That(migrated!.Source).IsEqualTo(Use(after));
    }

    private static string Use(string match) =>
        Declarations
        + $$"""
            public static class Use
            {
                public static string Describe(Outcome outcome) => {{match}};
            }
            """;
}
