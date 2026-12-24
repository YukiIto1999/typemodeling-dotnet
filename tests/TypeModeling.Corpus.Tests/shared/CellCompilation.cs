using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Specification;
using LanguageVersion = TypeModeling.Specification.LanguageVersion;
using RoslynVersion = Microsoft.CodeAnalysis.CSharp.LanguageVersion;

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
internal sealed record Compiled(
    Compilation Compilation,
    IReadOnlyList<Observed> Diagnostics,
    byte[]? LibraryImage
);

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
        var (references, missing) =
            tooling == Tooling.Library
                ? CorpusHost.References(runtime)
                : (CorpusHost.FrameworkReferences(runtime), null);
        if (missing is not null)
        {
            return (null, missing);
        }

        var (parseOptions, options) = Options(version, runtime, enabled, nullable, tooling);
        var labels = new Dictionary<string, string?[]>(StringComparer.Ordinal)
        {
            [SourcePath] = Labels(source),
        };
        Observed[] libraryObserved = [];
        byte[]? libraryImage = null;
        if (library is not null)
        {
            labels[LibraryPath] = Labels(library);
            var (libraryCompilation, observed) = await CompileOne(
                    LibraryName,
                    CSharpSyntaxTree.ParseText(library, parseOptions, LibraryPath),
                    references,
                    options,
                    parseOptions,
                    tooling,
                    labels
                )
                .ConfigureAwait(false);
            using var image = new MemoryStream();
            if (!ForEmit(libraryCompilation).Emit(image).Success)
            {
                return (new(libraryCompilation, observed, null), null);
            }

            libraryObserved = observed;
            libraryImage = image.ToArray();
            references = references.Add(MetadataReference.CreateFromImage(libraryImage));
        }

        var (compilation, sourceObserved) = await CompileOne(
                "Probe",
                CSharpSyntaxTree.ParseText(source, parseOptions, SourcePath),
                references,
                options,
                parseOptions,
                tooling,
                labels
            )
            .ConfigureAwait(false);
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
            new CSharpParseOptions(
                (RoslynVersion)(int)version,
                preprocessorSymbols: CorpusHost.PreprocessorSymbols(runtime)
            ),
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: nullable
                    ? NullableContextOptions.Enable
                    : NullableContextOptions.Disable,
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
                compilation.Options.SpecificDiagnosticOptions.RemoveRange(
                    RaisedByAnalysisProps.Select(raised => raised.Key)
                )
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
        Compilation compilation = CSharpCompilation.Create(
            assemblyName,
            [tree],
            references,
            options
        );
        ImmutableArray<Diagnostic> generatorDiagnostics = [];
        if (tooling == Tooling.Library)
        {
            CSharpGeneratorDriver
                .Create(CorpusHost.Generators, parseOptions: parseOptions)
                .RunGeneratorsAndUpdateCompilation(
                    compilation,
                    out compilation,
                    out generatorDiagnostics
                );
        }

        var diagnostics =
            tooling == Tooling.Library
                ? await compilation
                    .WithAnalyzers(CorpusHost.Analyzers, new AnalyzerOptions([]))
                    .GetAllDiagnosticsAsync()
                    .ConfigureAwait(false)
                : compilation.GetDiagnostics();
        var observed = generatorDiagnostics
            .Concat(diagnostics)
            .Where(diagnostic =>
                diagnostic.Severity >= DiagnosticSeverity.Info && !diagnostic.IsSuppressed
            )
            .Select(diagnostic => new Observed(
                diagnostic.Id,
                Label(diagnostic, labels),
                diagnostic.Severity == DiagnosticSeverity.Error,
                diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)
            ))
            .ToArray();
        return (compilation, observed);
    }
}
