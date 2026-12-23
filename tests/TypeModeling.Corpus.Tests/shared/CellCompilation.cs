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
/// <param name="Label">
/// 開始行の label
/// label の無い行の「L{行}: {行の本文}」と生成の source の「generated:{file}」
/// </param>
/// <param name="IsError">error か</param>
/// <param name="Message">診断の本文</param>
internal sealed record Observed(string Id, string Label, bool IsError, string Message)
{
    /// <summary>
    /// 期待と比べる表記
    /// 言語に対応の診断がある TYPMOD のその ID への写し
    /// </summary>
    public string Display => $"{CorpusHost.Counterparts.GetValueOrDefault(Id, Id)} #{Label}";
}

/// <summary>セルの compile に TypeModeling を加えるか</summary>
internal enum Tooling
{
    /// <summary>
    /// 実行時の TypeModeling の build の参照と TypeModeling の generator・analyzer・suppressor の通過
    /// 利用者の build と同じ構成
    /// </summary>
    Library,

    /// <summary>
    /// 実行時の framework の参照だけの compile と TypeModeling の build も generator も analyzer も通さない構成
    /// 言語だけの意味(差分の oracle)
    /// </summary>
    Language,
}

/// <summary>compile の結果</summary>
/// <param name="Compilation">generator の出力を含む compilation</param>
/// <param name="Diagnostics">
/// 抑止されなかった info・warning・error
/// 参照する assembly の分を含む集合
/// </param>
/// <param name="LibraryImage">
/// 参照する assembly「Library」の image
/// 参照しないときの null
/// </param>
internal sealed record Compiled(Compilation Compilation, IReadOnlyList<Observed> Diagnostics, byte[]? LibraryImage);

/// <summary>セルの source の compile と Probe.Run の実行</summary>
internal static partial class CellCompilation
{
    private const string SourcePath = "case.cs";

    private const string LibraryPath = "library.cs";

    private const string LibraryName = "Library";

    /// <summary>TypeModeling.Analysis.props が利用者の build で error に上げる値を取りこぼす switch 式への compiler の診断</summary>
    private static readonly KeyValuePair<string, ReportDiagnostic>[] RaisedByAnalysisProps =
    [
        KeyValuePair.Create("CS8509", ReportDiagnostic.Error),
        KeyValuePair.Create("CS8524", ReportDiagnostic.Error),
        KeyValuePair.Create("CS8846", ReportDiagnostic.Error),
    ];

    /// <summary>source の言語の版と実行時での compile</summary>
    /// <param name="source">source</param>
    /// <param name="library">
    /// source が参照する assembly「Library」の source
    /// 参照しないときの null
    /// </param>
    /// <param name="version">言語の版</param>
    /// <param name="runtime">実行時</param>
    /// <param name="enabled">既定で無効のうち有効にする診断の ID</param>
    /// <param name="tooling">TypeModeling を加えるか</param>
    /// <param name="nullable">nullable の文脈を有効にするか</param>
    /// <returns>
    /// 結果か compile できない理由
    /// Library を emit できないときの Library の compile の結果
    /// </returns>
    public static async Task<(Compiled? Result, string? Missing)> Compile(
        string source,
        string? library,
        LanguageVersion version,
        Runtime runtime,
        IReadOnlyList<string> enabled,
        Tooling tooling,
        bool nullable
    )
    {
        var (references, missing) = tooling == Tooling.Library ? CorpusHost.References(runtime) : (CorpusHost.FrameworkReferences(runtime), null);
        if (missing is not null)
        {
            return (null, missing);
        }

        var (parseOptions, options) = Options(version, runtime, enabled, nullable, tooling);
        var labels = new Dictionary<string, string?[]>(StringComparer.Ordinal) { [SourcePath] = Labels(source) };
        Observed[] libraryObserved = [];
        byte[]? libraryImage = null;
        if (library is not null)
        {
            labels[LibraryPath] = Labels(library);
            var (libraryCompilation, observed) = await CompileOne(LibraryName, CSharpSyntaxTree.ParseText(library, parseOptions, LibraryPath), references, options, parseOptions, tooling, labels).ConfigureAwait(false);
            using var image = new MemoryStream();
            if (!ForEmit(libraryCompilation).Emit(image).Success)
            {
                return (new(libraryCompilation, observed, null), null);
            }

            libraryObserved = observed;
            libraryImage = image.ToArray();
            references = references.Add(MetadataReference.CreateFromImage(libraryImage));
        }

        var (compilation, sourceObserved) = await CompileOne("Probe", CSharpSyntaxTree.ParseText(source, parseOptions, SourcePath), references, options, parseOptions, tooling, labels).ConfigureAwait(false);
        return (new(compilation, [.. libraryObserved, .. sourceObserved], libraryImage), null);
    }

    /// <summary>セルの言語の版と実行時の parse と compile の設定</summary>
    /// <param name="version">言語の版</param>
    /// <param name="runtime">実行時</param>
    /// <param name="enabled">既定で無効のうち有効にする診断の ID</param>
    /// <param name="nullable">nullable の文脈を有効にするか</param>
    /// <param name="tooling">
    /// TypeModeling を加えるか
    /// 加えるときの props が上げる compiler の診断の error への引き上げ
    /// </param>
    /// <returns>parse の設定と compile の設定</returns>
    public static (CSharpParseOptions Parse, CSharpCompilationOptions Compilation) Options(
        LanguageVersion version,
        Runtime runtime,
        IReadOnlyList<string> enabled,
        bool nullable,
        Tooling tooling
    ) =>
        (
            new CSharpParseOptions((RoslynVersion)(int)version, preprocessorSymbols: CorpusHost.PreprocessorSymbols(runtime)),
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: nullable ? NullableContextOptions.Enable : NullableContextOptions.Disable,
                specificDiagnosticOptions: enabled
                    .Select(id => KeyValuePair.Create(id, ReportDiagnostic.Warn))
                    .Concat(tooling == Tooling.Library ? RaisedByAnalysisProps : [])
            )
        );

    /// <summary>
    /// emit に渡す compilation
    /// props が上げた診断の compiler の既定の重大度への戻し
    /// </summary>
    /// <param name="compilation">compile の設定を持つ compilation</param>
    /// <returns>props が上げた診断の設定を除いた compilation</returns>
    /// <remarks>
    /// suppressor を通さない emit で上げたままの suppressor が抑える網羅の switch 式の失敗
    /// 抑止されない分は emit の前の analyzer と suppressor を通した観測が error として拾う箇所
    /// </remarks>
    private static Compilation ForEmit(Compilation compilation) =>
        compilation.WithOptions(
            compilation.Options.WithSpecificDiagnosticOptions(
                compilation.Options.SpecificDiagnosticOptions.RemoveRange(RaisedByAnalysisProps.Select(raised => raised.Key))
            )
        );

    private static async Task<(Compilation Compilation, Observed[] Observed)> CompileOne(
        string assemblyName,
        SyntaxTree tree,
        ImmutableArray<MetadataReference> references,
        CSharpCompilationOptions options,
        CSharpParseOptions parseOptions,
        Tooling tooling,
        IReadOnlyDictionary<string, string?[]> labels
    )
    {
        Compilation compilation = CSharpCompilation.Create(assemblyName, [tree], references, options);
        ImmutableArray<Diagnostic> generatorDiagnostics = [];
        if (tooling == Tooling.Library)
        {
            CSharpGeneratorDriver.Create(CorpusHost.Generators, parseOptions: parseOptions).RunGeneratorsAndUpdateCompilation(compilation, out compilation, out generatorDiagnostics);
        }

        var diagnostics = tooling == Tooling.Library
            ? await compilation.WithAnalyzers(CorpusHost.Analyzers, new AnalyzerOptions([])).GetAllDiagnosticsAsync().ConfigureAwait(false)
            : compilation.GetDiagnostics();
        var observed = generatorDiagnostics
            .Concat(diagnostics)
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Info && !diagnostic.IsSuppressed)
            .Select(diagnostic => new Observed(diagnostic.Id, Label(diagnostic, labels), diagnostic.Severity == DiagnosticSeverity.Error, diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)))
            .ToArray();
        return (compilation, observed);
    }

    /// <summary>compile した assembly の Probe.Run() の使い捨ての load context での実行</summary>
    /// <param name="compiled">
    /// compile の結果
    /// props が error に上げた compiler の診断を既定の重大度に戻した emit
    /// </param>
    /// <param name="runtime">
    /// compile した実行時
    /// netstandard2.0 のときの TypeModeling の netstandard2.0 の build の読み込み
    /// net11.0 のときの net11.0 の実行時の子 process での TypeModeling の net11.0 の build の読み込み
    /// </param>
    /// <param name="tooling">compile に TypeModeling を加えたか</param>
    /// <returns>戻り値か実行できない理由</returns>
    public static async Task<string> Run(Compiled compiled, Runtime runtime, Tooling tooling)
    {
        using var image = new MemoryStream();
        var emitted = ForEmit(compiled.Compilation).Emit(image);
        if (!emitted.Success)
        {
            return $"(emit の失敗: {string.Join(", ", emitted.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.Id))})";
        }

        if (runtime == Runtime.Net11)
        {
            return await Net11Probes.Run(image.ToArray(), compiled.LibraryImage, tooling == Tooling.Library ? CorpusHost.AssetDirectory(runtime) : null).ConfigureAwait(false);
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

    /// <summary>
    /// probe の使い捨ての load context
    /// TypeModeling だけの指定の置き場の build からの読み込みと Library の image からの読み込み
    /// 他の assembly の host との共有
    /// </summary>
    /// <param name="typeModelingDirectory">
    /// TypeModeling の build の置き場
    /// null のときの host の net10.0 の build
    /// </param>
    /// <param name="libraryImage">
    /// probe が参照する assembly「Library」の image
    /// 参照しないときの null
    /// </param>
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
