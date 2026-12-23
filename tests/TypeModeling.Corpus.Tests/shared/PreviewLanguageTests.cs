using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using Runtime = TypeModeling.Specification.Runtime;

namespace TypeModeling.Corpus.Tests;

/// <summary>LangVersion を preview にした project のこの host のコンパイラが持つ C# 15 の機能に合わせた扱い</summary>
/// <remarks>
/// C# 15 の版の値より大きい preview の版の値と C# 15 を知らないコンパイラの union も closed も持たない preview
/// 仕様の言語の版に preview が無いことによるセルでなくこのテストの三つの host での確認
/// </remarks>
public sealed class PreviewLanguageTests
{
    private const string Source = """
        using System.Runtime.CompilerServices;
        using TypeModeling.Domain;

        public sealed class Cat { }
        public sealed class Dog { }

        [Union]
        public partial struct Pet
        {
            partial void Case(Cat value);
            partial void Case(Dog value);
        }

        [Closed]
        public abstract partial class Shape
        {
            public sealed class Circle : Shape { }
        }

        public static class Probe
        {
            public static string Run()
            {
                Pet pet = new Cat();
                return pet.Value switch { Cat => "cat", Dog => "dog" };
            }
        }
        """;

    private static readonly CSharpParseOptions Preview = new(LanguageVersion.Preview);

    /// <summary>その書き換えの先の構文をこの host のコンパイラが preview で受け付けるときだけ出る移行の診断と常に compile できるライブラリの形</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Migrations_under_preview_follow_what_the_running_compiler_accepts()
    {
        var unions = Accepts("union U(int);", "UnionDeclaration");
        var closed = Accepts("closed class C { }", "ClosedKeyword");
        var (references, _) = CorpusHost.References(Runtime.Net10);
        CSharpGeneratorDriver
            .Create(CorpusHost.Generators, parseOptions: Preview)
            .RunGeneratorsAndUpdateCompilation(
                CSharpCompilation.Create(
                    "Probe",
                    [CSharpSyntaxTree.ParseText(Source, Preview)],
                    references,
                    new CSharpCompilationOptions(
                        OutputKind.DynamicallyLinkedLibrary,
                        nullableContextOptions: NullableContextOptions.Enable
                    )
                ),
                out var compilation,
                out _
            );
        var diagnostics = await compilation
            .WithAnalyzers(CorpusHost.Analyzers, new AnalyzerOptions([]))
            .GetAllDiagnosticsAsync()
            .ConfigureAwait(false);
        var ids = diagnostics.Select(diagnostic => diagnostic.Id).ToHashSet(StringComparer.Ordinal);

        await Assert
            .That(
                string.Join(
                    ", ",
                    diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                )
            )
            .IsEmpty();
        await Assert.That(ids.Contains("TYPMOD301")).IsEqualTo(unions);
        await Assert.That(ids.Contains("TYPMOD302")).IsEqualTo(unions);
        await Assert.That(ids.Contains("TYPMOD303")).IsEqualTo(closed);
    }

    /// <summary>この host のコンパイラが preview で構文を誤りなく読み指定の種類の構文の要素を作るか</summary>
    /// <param name="text">C# 15 の構文の source</param>
    /// <param name="kind">その構文が作る SyntaxKind の名前</param>
    /// <returns>誤りが無くその種類の node か token が在るときの true</returns>
    private static bool Accepts(string text, string kind)
    {
        var tree = CSharpSyntaxTree.ParseText(text, Preview);
        return !tree.GetDiagnostics()
                .Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            && tree.GetRoot()
                .DescendantNodesAndTokens()
                .Any(element => element.Kind().ToString() == kind);
    }
}
