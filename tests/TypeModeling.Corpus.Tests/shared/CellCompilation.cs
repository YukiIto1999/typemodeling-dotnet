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
/// <param name="Diagnostics">抑止されなかった warning と error</param>
internal sealed record Compiled(Compilation Compilation, IReadOnlyList<Observed> Diagnostics);

/// <summary>セルの source の compile と Probe.Run の実行</summary>
internal static partial class CellCompilation
{
    private const string SourcePath = "case.cs";

    /// <summary>source を言語の版と実行時で compile する</summary>
    /// <param name="source">source</param>
    /// <param name="version">言語の版</param>
    /// <param name="runtime">実行時</param>
    /// <param name="enabled">既定で無効のうち有効にする診断の ID</param>
    /// <param name="withAnalyzers">TypeModeling の analyzer と suppressor を通すか。generator は常に通す</param>
    /// <returns>結果か、compile できない理由</returns>
    public static async Task<(Compiled? Result, string? Missing)> Compile(string source, LanguageVersion version, Runtime runtime, IReadOnlyList<string> enabled, bool withAnalyzers)
    {
        var (references, missing) = CorpusHost.References(runtime);
        if (missing is not null)
        {
            return (null, missing);
        }

        var parseOptions = new CSharpParseOptions((RoslynVersion)(int)version, preprocessorSymbols: CorpusHost.PreprocessorSymbols(runtime));
        var options = new CSharpCompilationOptions(
            OutputKind.DynamicallyLinkedLibrary,
            nullableContextOptions: version >= LanguageVersion.CSharp8 ? NullableContextOptions.Enable : NullableContextOptions.Disable,
            specificDiagnosticOptions: enabled.Select(id => KeyValuePair.Create(id, ReportDiagnostic.Warn))
        );
        var tree = CSharpSyntaxTree.ParseText(source, parseOptions, SourcePath);
        CSharpGeneratorDriver
            .Create(CorpusHost.Generators, parseOptions: parseOptions)
            .RunGeneratorsAndUpdateCompilation(CSharpCompilation.Create("Probe", [tree], references, options), out var compilation, out var generatorDiagnostics);
        var diagnostics = withAnalyzers
            ? await compilation.WithAnalyzers(CorpusHost.Analyzers, new AnalyzerOptions([])).GetAllDiagnosticsAsync().ConfigureAwait(false)
            : compilation.GetDiagnostics();
        var labels = Labels(source);
        var observed = generatorDiagnostics
            .Concat(diagnostics)
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning && !diagnostic.IsSuppressed)
            .Select(diagnostic => new Observed(diagnostic.Id, Label(diagnostic, labels), diagnostic.Severity == DiagnosticSeverity.Error, diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)))
            .ToArray();
        return (new(compilation, observed), null);
    }

    /// <summary>compile した assembly の Probe.Run() を、使い捨ての load context で実行する</summary>
    /// <param name="compilation">error の無い compilation</param>
    /// <param name="runtime">compile した実行時。netstandard2.0 なら TypeModeling の netstandard2.0 の build を読み込む</param>
    /// <returns>戻り値か、実行できない理由</returns>
    public static string Run(Compilation compilation, Runtime runtime)
    {
        using var image = new MemoryStream();
        var emitted = compilation.Emit(image);
        if (!emitted.Success)
        {
            return $"(emit の失敗: {string.Join(", ", emitted.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.Id))})";
        }

        image.Position = 0;
        var context = new ProbeLoadContext(runtime == Runtime.NetStandard20 ? CorpusHost.AssetDirectory(runtime) : null);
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

    private static string Label(Diagnostic diagnostic, string?[] labels)
    {
        var location = diagnostic.Location;
        if (!location.IsInSource)
        {
            return "";
        }

        if (location.SourceTree?.FilePath != SourcePath)
        {
            return $"generated:{Path.GetFileName(location.SourceTree?.FilePath)}";
        }

        var line = location.GetLineSpan().StartLinePosition.Line;
        return labels[line] ?? $"L{line + 1}: {location.SourceTree.GetText().Lines[line].ToString().Trim()}";
    }

    [GeneratedRegex(@"//\s*#(?<label>[\w.-]+)\s*$")]
    private static partial Regex LabelPattern();

    /// <summary>probe の使い捨ての load context。TypeModeling だけを指定の置き場の build から読み、他は host と共有する</summary>
    /// <param name="typeModelingDirectory">TypeModeling の build の置き場。null なら host の net10.0 の build を使う</param>
    private sealed class ProbeLoadContext(string? typeModelingDirectory) : AssemblyLoadContext("corpus-probe", isCollectible: true)
    {
        protected override Assembly? Load(AssemblyName assemblyName) =>
            typeModelingDirectory is not null && assemblyName.Name == "TypeModeling"
                ? LoadFromAssemblyPath(Path.Combine(typeModelingDirectory, "TypeModeling.dll"))
                : null;
    }
}
