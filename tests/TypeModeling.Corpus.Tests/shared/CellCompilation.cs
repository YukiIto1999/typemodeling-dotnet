using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Specification;
using RoslynVersion = Microsoft.CodeAnalysis.CSharp.LanguageVersion;
using LanguageVersion = TypeModeling.Specification.LanguageVersion;

namespace TypeModeling.Corpus.Tests;

/// <summary>compile で観測した一つの診断</summary>
/// <param name="Id">診断の ID</param>
/// <param name="Label">開始行の label。label の無い行は「L{行}: {行の本文}」、生成の source は「generated:{file}」</param>
/// <param name="IsError">error か</param>
/// <param name="Message">診断の本文</param>
internal sealed record Observed(string Id, string Label, bool IsError, string Message)
{
    /// <summary>期待と比べる表記。TYPMOD は言語に対応の診断があればその ID に写す</summary>
    public string Display => $"{CorpusHost.Counterparts.GetValueOrDefault(Id, Id)} #{Label}";
}

/// <summary>compile の結果</summary>
/// <param name="Compilation">generator の出力を含む compilation</param>
/// <param name="Diagnostics">抑止されなかった warning と error。参照する assembly の分を含む</param>
/// <param name="LibraryImage">参照する assembly「Library」の image。参照しなければ null</param>
internal sealed record Compiled(Compilation Compilation, IReadOnlyList<Observed> Diagnostics, byte[]? LibraryImage);

/// <summary>セルの source の compile と Probe.Run の実行</summary>
internal static partial class CellCompilation
{
    private const string SourcePath = "case.cs";

    private const string LibraryPath = "library.cs";

    private const string LibraryName = "Library";

    /// <summary>source を言語の版と実行時で compile する</summary>
    /// <param name="source">source</param>
    /// <param name="library">source が参照する assembly「Library」の source。null なら参照しない</param>
    /// <param name="version">言語の版</param>
    /// <param name="runtime">実行時</param>
    /// <param name="enabled">既定で無効のうち有効にする診断の ID</param>
    /// <param name="withAnalyzers">TypeModeling の analyzer と suppressor を通すか。generator は常に通す</param>
    /// <returns>結果か、compile できない理由。Library を emit できなければ Library の compile の結果</returns>
    public static async Task<(Compiled? Result, string? Missing)> Compile(string source, string? library, LanguageVersion version, Runtime runtime, IReadOnlyList<string> enabled, bool withAnalyzers)
    {
        var (references, missing) = CorpusHost.References(runtime);
        if (missing is not null)
        {
            return (null, missing);
        }

        var (parseOptions, options) = Options(version, runtime, enabled);
        var labels = new Dictionary<string, string?[]>(StringComparer.Ordinal) { [SourcePath] = Labels(source) };
        Observed[] libraryObserved = [];
        byte[]? libraryImage = null;
        if (library is not null)
        {
            labels[LibraryPath] = Labels(library);
            var (libraryCompilation, observed) = await CompileOne(LibraryName, CSharpSyntaxTree.ParseText(library, parseOptions, LibraryPath), references, options, parseOptions, withAnalyzers, labels).ConfigureAwait(false);
            using var image = new MemoryStream();
            if (!libraryCompilation.Emit(image).Success)
            {
                return (new(libraryCompilation, observed, null), null);
            }

            libraryObserved = observed;
            libraryImage = image.ToArray();
            references = references.Add(MetadataReference.CreateFromImage(libraryImage));
        }

        var (compilation, sourceObserved) = await CompileOne("Probe", CSharpSyntaxTree.ParseText(source, parseOptions, SourcePath), references, options, parseOptions, withAnalyzers, labels).ConfigureAwait(false);
        return (new(compilation, [.. libraryObserved, .. sourceObserved], libraryImage), null);
    }

    /// <summary>セルの言語の版と実行時の parse と compile の設定</summary>
    /// <param name="version">言語の版</param>
    /// <param name="runtime">実行時</param>
    /// <param name="enabled">既定で無効のうち有効にする診断の ID</param>
    /// <returns>parse の設定と compile の設定</returns>
    public static (CSharpParseOptions Parse, CSharpCompilationOptions Compilation) Options(LanguageVersion version, Runtime runtime, IReadOnlyList<string> enabled) =>
        (
            new CSharpParseOptions((RoslynVersion)(int)version, preprocessorSymbols: CorpusHost.PreprocessorSymbols(runtime)),
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: version >= LanguageVersion.CSharp8 ? NullableContextOptions.Enable : NullableContextOptions.Disable,
                specificDiagnosticOptions: enabled.Select(id => KeyValuePair.Create(id, ReportDiagnostic.Warn))
            )
        );

    private static async Task<(Compilation Compilation, Observed[] Observed)> CompileOne(
        string assemblyName,
        SyntaxTree tree,
        ImmutableArray<MetadataReference> references,
        CSharpCompilationOptions options,
        CSharpParseOptions parseOptions,
        bool withAnalyzers,
        IReadOnlyDictionary<string, string?[]> labels
    )
    {
        CSharpGeneratorDriver
            .Create(CorpusHost.Generators, parseOptions: parseOptions)
            .RunGeneratorsAndUpdateCompilation(CSharpCompilation.Create(assemblyName, [tree], references, options), out var compilation, out var generatorDiagnostics);
        var diagnostics = withAnalyzers
            ? await compilation.WithAnalyzers(CorpusHost.Analyzers, new AnalyzerOptions([])).GetAllDiagnosticsAsync().ConfigureAwait(false)
            : compilation.GetDiagnostics();
        var observed = generatorDiagnostics
            .Concat(diagnostics)
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning && !diagnostic.IsSuppressed)
            .Select(diagnostic => new Observed(diagnostic.Id, Label(diagnostic, labels), diagnostic.Severity == DiagnosticSeverity.Error, diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)))
            .ToArray();
        return (compilation, observed);
    }

    /// <summary>compile した assembly の Probe.Run() を、使い捨ての load context で実行する</summary>
    /// <param name="compiled">error の無い compile の結果</param>
    /// <param name="runtime">compile した実行時。netstandard2.0 なら TypeModeling の netstandard2.0 の build を読み込む</param>
    /// <returns>戻り値か、実行できない理由</returns>
    public static string Run(Compiled compiled, Runtime runtime)
    {
        using var image = new MemoryStream();
        var emitted = compiled.Compilation.Emit(image);
        if (!emitted.Success)
        {
            return $"(emit の失敗: {string.Join(", ", emitted.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.Id))})";
        }

        image.Position = 0;
        var context = new ProbeLoadContext(runtime == Runtime.NetStandard20 ? CorpusHost.AssetDirectory(runtime) : null, compiled.LibraryImage);
        try
        {
            var run = context.LoadFromStream(image).GetType("Probe")?.GetMethod("Run", BindingFlags.Public | BindingFlags.Static, Type.EmptyTypes);
            return run is null ? "(public static string Probe.Run() が無い)" : run.Invoke(null, null) as string ?? "(null)";
        }
        catch (TargetInvocationException exception)
        {
            return $"(例外: {exception.InnerException?.GetType().Name}: {exception.InnerException?.Message})";
        }
        finally
        {
            context.Unload();
        }
    }

    private static string?[] Labels(string source) =>
        [.. source.ReplaceLineEndings("\n").Split('\n').Select(line => LabelPattern().Match(line) is { Success: true } match ? match.Groups["label"].Value : null)];

    private static string Label(Diagnostic diagnostic, IReadOnlyDictionary<string, string?[]> labels)
    {
        var location = diagnostic.Location;
        if (!location.IsInSource)
        {
            return "";
        }

        if (location.SourceTree is not { FilePath: var path } tree || !labels.TryGetValue(path, out var lines))
        {
            return $"generated:{Path.GetFileName(location.SourceTree?.FilePath)}";
        }

        var line = location.GetLineSpan().StartLinePosition.Line;
        var place = path == LibraryPath ? "library:" : "";
        return lines[line] ?? $"{place}L{line + 1}: {tree.GetText().Lines[line].ToString().Trim()}";
    }

    [GeneratedRegex(@"//\s*#(?<label>[\w.-]+)\s*$")]
    private static partial Regex LabelPattern();

    /// <summary>probe の使い捨ての load context。TypeModeling だけを指定の置き場の build から読み、Library を image から読み、他は host と共有する</summary>
    /// <param name="typeModelingDirectory">TypeModeling の build の置き場。null なら host の net10.0 の build を使う</param>
    /// <param name="libraryImage">probe が参照する assembly「Library」の image。参照しなければ null</param>
    private sealed class ProbeLoadContext(string? typeModelingDirectory, byte[]? libraryImage) : AssemblyLoadContext("corpus-probe", isCollectible: true)
    {
        protected override Assembly? Load(AssemblyName assemblyName) =>
            assemblyName.Name switch
            {
                "TypeModeling" when typeModelingDirectory is not null => LoadFromAssemblyPath(Path.Combine(typeModelingDirectory, "TypeModeling.dll")),
                LibraryName when libraryImage is not null => LoadFromStream(new MemoryStream(libraryImage)),
                _ => null,
            };
    }
}
