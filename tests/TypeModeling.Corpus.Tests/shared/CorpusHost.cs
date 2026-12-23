using System.Collections.Immutable;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Analyzers.Suppression.Exhaustiveness;
using TypeModeling.CodeFixes.Union;
using TypeModeling.Domain;
using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>この host のコンパイラとセルの compile が使う参照・generator・analyzer</summary>
internal static class CorpusHost
{
    /// <summary>この host が読み込んだ Roslyn の版に当たる仕様のコンパイラ</summary>
    public static Compiler Compiler { get; } =
        Detect(typeof(CSharpCompilation).Assembly.GetName().Version!);

    /// <summary>この host のセルの key の先頭</summary>
    public static string Scope { get; } = $"corpus:{Compiler}:";

    /// <summary>TypeModeling の全ての generator</summary>
    public static ImmutableArray<ISourceGenerator> Generators { get; } = LoadGenerators();

    /// <summary>TypeModeling の全ての analyzer と suppressor</summary>
    public static ImmutableArray<DiagnosticAnalyzer> Analyzers { get; } = LoadAnalyzers();

    /// <summary>TypeModeling の全ての code fix</summary>
    public static ImmutableArray<CodeFixProvider> CodeFixes { get; } =
    [
        .. typeof(MigrateUnionPartialConstructorFormFix)
            .Assembly.GetTypes()
            .Where(type =>
                !type.IsAbstract
                && type.GetCustomAttribute<ExportCodeFixProviderAttribute>() is not null
            )
            .Select(type => (CodeFixProvider)Activator.CreateInstance(type)!),
    ];

    /// <summary>言語に対応の診断がある TYPMOD の診断からその言語の診断の ID への写し</summary>
    public static IReadOnlyDictionary<string, string> Counterparts { get; } =
        Catalog
            .Current.Diagnostics.Select(entry => entry.Value)
            .Where(diagnostic =>
                diagnostic.Mechanism == DiagnosticMechanism.Analyzer
                && diagnostic.LanguageCounterpart is not null
            )
            .ToDictionary(
                diagnostic => diagnostic.Id,
                diagnostic => diagnostic.LanguageCounterpart!,
                StringComparer.Ordinal
            );

    /// <summary>言語(コンパイラ)の診断か</summary>
    /// <param name="id">診断の ID</param>
    /// <returns>CS で始まるなら true</returns>
    public static bool IsLanguageDiagnostic(string id) =>
        id.StartsWith("CS", StringComparison.Ordinal);

    /// <summary>
    /// 実行時の参照
    /// TypeModeling のその target framework の build が無いときの理由
    /// </summary>
    /// <param name="runtime">実行時</param>
    /// <returns>参照か参照を作れない理由</returns>
    public static (ImmutableArray<MetadataReference> References, string? Missing) References(
        Runtime runtime
    ) =>
        runtime switch
        {
            Runtime.NetStandard20 => NetStandard20References,
            Runtime.Net10 => Net10References,
            Runtime.Net11 => Net11References,
        };

    /// <summary>
    /// 実行時の framework だけの参照
    /// TypeModeling の build を含まない参照
    /// </summary>
    /// <param name="runtime">実行時</param>
    /// <returns>参照</returns>
    public static ImmutableArray<MetadataReference> FrameworkReferences(Runtime runtime) =>
        Frameworks[runtime];

    private static readonly Dictionary<Runtime, ImmutableArray<MetadataReference>> Frameworks =
        new()
        {
            [Runtime.NetStandard20] = [.. Basic.Reference.Assemblies.NetStandard20.References.All],
            [Runtime.Net10] = [.. Basic.Reference.Assemblies.Net100.References.All],
            [Runtime.Net11] = [.. Basic.Reference.Assemblies.Net110.References.All],
        };

    /// <summary>host の出力に写した TypeModeling のその target framework の build の置き場</summary>
    /// <param name="runtime">netstandard2.0 か net11.0</param>
    /// <returns>置き場の絶対パス</returns>
    public static string AssetDirectory(Runtime runtime) =>
        Path.Combine(
            AppContext.BaseDirectory,
            "typemodeling",
            runtime == Runtime.NetStandard20 ? "netstandard2.0" : "net11.0"
        );

    /// <summary>
    /// 実行時の target framework の preprocessor の記号
    /// 利用者の SDK が定義するものと同じ記号
    /// </summary>
    /// <param name="runtime">実行時</param>
    /// <returns>記号</returns>
    public static IEnumerable<string> PreprocessorSymbols(Runtime runtime) =>
        runtime switch
        {
            Runtime.NetStandard20 =>
            [
                "NETSTANDARD",
                "NETSTANDARD2_0",
                "NETSTANDARD1_0_OR_GREATER",
                "NETSTANDARD2_0_OR_GREATER",
            ],
            Runtime.Net10 => Net(10),
            Runtime.Net11 => Net(11),
        };

    /// <summary>Roslyn の assembly の版からの仕様のコンパイラの決定</summary>
    /// <param name="version">Microsoft.CodeAnalysis.CSharp の assembly の版</param>
    /// <returns>仕様のコンパイラ</returns>
    /// <exception cref="InvalidOperationException">対応のコンパイラ以外</exception>
    public static Compiler Detect(Version version) =>
        (version.Major, version.Minor) switch
        {
            (4, 14) => Compiler.Roslyn414,
            (5, 0) => Compiler.Roslyn50,
            (5, 12) => Compiler.Roslyn512,
            _ => throw new InvalidOperationException(
                $"Roslyn {version} は仕様の対応のコンパイラでない"
            ),
        };

    private static (ImmutableArray<MetadataReference>, string?) Net10References { get; } =
        (
            [
                .. Basic.Reference.Assemblies.Net100.References.All,
                MetadataReference.CreateFromFile(typeof(Unit).Assembly.Location),
            ],
            null
        );

    private static (ImmutableArray<MetadataReference>, string?) NetStandard20References { get; } =
        Asset(Runtime.NetStandard20, Basic.Reference.Assemblies.NetStandard20.References.All);

    private static (ImmutableArray<MetadataReference>, string?) Net11References { get; } =
        Asset(Runtime.Net11, Basic.Reference.Assemblies.Net110.References.All);

    private static (ImmutableArray<MetadataReference>, string?) Asset(
        Runtime runtime,
        IEnumerable<MetadataReference> framework
    )
    {
        var directory = AssetDirectory(runtime);
        return Directory.Exists(directory)
            ? (
                [
                    .. framework,
                    .. Directory
                        .EnumerateFiles(directory, "*.dll")
                        .Select(path => MetadataReference.CreateFromFile(path)),
                ],
                null
            )
            : (
                [],
                $"TypeModeling の {runtime} の build が host の出力に無い(net11.0 は SDK 11 以上で build する)"
            );
    }

    private static readonly string[] NetCoreAppVersions =
    [
        "1_0",
        "1_1",
        "2_0",
        "2_1",
        "2_2",
        "3_0",
        "3_1",
    ];

    private static string[] Net(int major) =>
        [
            "NET",
            $"NET{major}_0",
            "NETCOREAPP",
            .. NetCoreAppVersions.Select(version => $"NETCOREAPP{version}_OR_GREATER"),
            .. Enumerable.Range(5, major - 4).Select(version => $"NET{version}_0_OR_GREATER"),
        ];

    private static Type[] AnalyzerTypes() =>
        [
            .. typeof(ExhaustivenessSuppressor)
                .Assembly.GetTypes()
                .Where(type => !type.IsAbstract && !type.ContainsGenericParameters),
        ];

    private static ImmutableArray<ISourceGenerator> LoadGenerators() =>
        [
            .. AnalyzerTypes()
                .Where(type => type.GetCustomAttribute<GeneratorAttribute>() is not null)
                .Select(type =>
                    Activator.CreateInstance(type) switch
                    {
                        IIncrementalGenerator incremental => incremental.AsSourceGenerator(),
                        ISourceGenerator generator => generator,
                        var other => throw new InvalidOperationException(
                            $"{other?.GetType()} は generator でない"
                        ),
                    }
                ),
        ];

    private static ImmutableArray<DiagnosticAnalyzer> LoadAnalyzers() =>
        [
            .. AnalyzerTypes()
                .Where(type => type.GetCustomAttribute<DiagnosticAnalyzerAttribute>() is not null)
                .Select(type => (DiagnosticAnalyzer)Activator.CreateInstance(type)!),
        ];
}
