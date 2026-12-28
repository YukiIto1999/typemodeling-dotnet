using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TypeModeling.Corpus.Tests;

namespace TypeModeling.Analyzers.Tests;

/// <summary>code fix が直した source の generator を通した compile</summary>
internal static class FixCompilation
{
    /// <summary>直した source の compile の error</summary>
    /// <param name="environment">code fix を適用した project の設定</param>
    /// <param name="sources">直した source
    /// Library は Probe が参照する別の assembly</param>
    /// <returns>generator の出力を含む compile の error の本文</returns>
    internal static string[] Errors(FixEnvironment environment, FixSources sources)
    {
        var references = environment.References;
        var errors = new List<Diagnostic>();
        if (sources.Library is not null)
        {
            var library = Compile("Library", sources.Library, environment, references, errors);
            references = references.Add(library.ToMetadataReference());
        }

        Compile("Probe", sources.Source, environment, references, errors);
        return [.. errors.Select(error => error.ToString())];
    }

    /// <summary>source を読めない別の assembly の参照</summary>
    /// <param name="environment">project の設定</param>
    /// <param name="source">別の assembly の source</param>
    /// <returns>generator の出力を含む assembly の metadata の参照</returns>
    internal static MetadataReference Metadata(FixEnvironment environment, string source)
    {
        var library = Compile("Library", source, environment, environment.References, []);
        using var stream = new MemoryStream();
        var result = library.Emit(stream);
        if (!result.Success)
            throw new InvalidOperationException(
                string.Join(Environment.NewLine, result.Diagnostics)
            );

        return MetadataReference.CreateFromImage(stream.ToArray());
    }

    /// <summary>一つの assembly の compile</summary>
    /// <param name="name">assembly 名</param>
    /// <param name="source">source</param>
    /// <param name="environment">project の設定</param>
    /// <param name="references">metadata の参照</param>
    /// <param name="errors">error の集め先</param>
    /// <returns>generator の出力を含む compilation</returns>
    private static Compilation Compile(
        string name,
        string source,
        FixEnvironment environment,
        IEnumerable<MetadataReference> references,
        List<Diagnostic> errors
    )
    {
        var compilation = CSharpCompilation.Create(
            name,
            [CSharpSyntaxTree.ParseText(source, environment.ParseOptions)],
            references,
            environment.CompilationOptions
        );
        CSharpGeneratorDriver
            .Create(environment.Generators, parseOptions: environment.ParseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var generated, out var diagnostics);
        errors.AddRange(
            diagnostics
                .Concat(generated.GetDiagnostics())
                .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
        );
        return generated;
    }
}
