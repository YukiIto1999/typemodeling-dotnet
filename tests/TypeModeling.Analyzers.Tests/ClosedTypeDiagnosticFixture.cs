using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Analyzers.Diagnostics.ClosedEnum;
using TypeModeling.Analyzers.Diagnostics.ClosedType;
using TypeModeling.Analyzers.Diagnostics.UnreachableArm;
using TypeModeling.Analyzers.Generation.ClosedSubtypeCount;
using TypeModeling.Analyzers.Suppression.Exhaustiveness;

namespace TypeModeling.Analyzers.Tests;

/// <summary>閉じた型の診断と抑止の実行基盤</summary>
internal static class ClosedTypeDiagnosticFixture
{
    // attribute は metadata 名で判定されるため実 assembly を参照しない同名 attribute の合成
    private const string ClosedAttributeSource = """
        namespace TypeModeling.Domain;

        [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Enum, Inherited = false, AllowMultiple = false)]
        public sealed class ClosedAttribute : System.Attribute;

        [System.AttributeUsage(System.AttributeTargets.Assembly, AllowMultiple = true)]
        public sealed class ClosedSubtypeCountAttribute(System.Type closedType, int directSubtypeCount) : System.Attribute
        {
            public System.Type ClosedType { get; } = closedType;
            public int DirectSubtypeCount { get; } = directSubtypeCount;
        }
        """;

    /// <summary>閉じた型の analyzer と suppressor を全て当てた診断</summary>
    /// <param name="source">検査対象の C# source</param>
    /// <param name="references">追加で参照する assembly</param>
    /// <returns>抑止された診断を含む全ての診断</returns>
    internal static Task<ImmutableArray<Diagnostic>> Run(
        string source,
        params MetadataReference[] references
    ) => Analyze(ClosedCompilation(source, references));

    /// <summary>指定した言語の版で compiler の診断を抑止した suppressor の抑止規則の ID</summary>
    /// <param name="source">検査対象の C# source</param>
    /// <param name="languageVersion">検査対象の言語の版</param>
    /// <param name="diagnosticId">抑止された compiler の診断の ID</param>
    /// <returns>その ID の抑止された診断ごとの抑止規則の ID</returns>
    internal static async Task<ImmutableArray<string>> SuppressionIds(
        string source,
        LanguageVersion languageVersion,
        string diagnosticId
    )
    {
        var compilation = Compilation(
            ProbeAssemblyName,
            [source, ClosedAttributeSource],
            [],
            languageVersion
        );
        var diagnostics = await Analyze(compilation);
        return
        [
            .. diagnostics
                .Where(diagnostic => diagnostic.Id == diagnosticId && diagnostic.IsSuppressed)
                .SelectMany(diagnostic =>
                    diagnostic.GetSuppressionInfo(compilation)!.ProgrammaticSuppressions
                )
                .Select(suppression => suppression.Descriptor.Id),
        ];
    }

    /// <summary>compilation への閉じた型の analyzer と suppressor の適用</summary>
    /// <param name="compilation">検査対象の compilation</param>
    /// <returns>抑止された診断を含む全ての診断</returns>
    private static async Task<ImmutableArray<Diagnostic>> Analyze(CSharpCompilation compilation)
    {
        var options = new CompilationWithAnalyzersOptions(
            new AnalyzerOptions([]),
            onAnalyzerException: null,
            concurrentAnalysis: false,
            logAnalyzerExecutionTime: false,
            reportSuppressedDiagnostics: true
        );
        var withAnalyzers = compilation.WithAnalyzers(
            [
                new ExhaustivenessSuppressor(),
                new ClosedTypeDeclarationAnalyzer(),
                new UnreachableArmAnalyzer(),
                new ClosedEnumAnalyzer(),
            ],
            options
        );

        return await withAnalyzers.GetAllDiagnosticsAsync().WithoutAnalyzerFailures();
    }

    /// <summary>検査対象の assembly 名</summary>
    /// <remarks>別 assembly が InternalsVisibleTo で検査対象を friend に指定できるための固定の名前</remarks>
    internal const string ProbeAssemblyName = "closed-type-probe";

    /// <summary>閉じた型の attribute を足した compilation の構築</summary>
    /// <param name="source">検査対象の C# source</param>
    /// <param name="references">追加で参照する assembly</param>
    /// <returns>検査対象と attribute を含む compilation</returns>
    internal static CSharpCompilation ClosedCompilation(
        string source,
        MetadataReference[] references
    ) =>
        Compilation(
            ProbeAssemblyName,
            [source, ClosedAttributeSource],
            references,
            LanguageVersion.Latest
        );

    /// <summary>閉じた型を宣言する別 assembly の構築</summary>
    /// <param name="source">別 assembly の C# source</param>
    /// <param name="recordSubtypeCounts">直接の派生の数を記録する generator を通す場合に true</param>
    /// <returns>検査対象から参照する metadata</returns>
    internal static MetadataReference Library(string source, bool recordSubtypeCounts = true)
    {
        Compilation compilation = Compilation(
            LibraryAssemblyName(),
            [source, ClosedAttributeSource],
            [],
            LanguageVersion.Latest
        );
        if (recordSubtypeCounts)
        {
            CSharpGeneratorDriver
                .Create(new ClosedSubtypeCountGenerator())
                .RunGeneratorsAndUpdateCompilation(compilation, out compilation, out _);
        }

        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        if (!result.Success)
            throw new InvalidOperationException(
                string.Join(Environment.NewLine, result.Diagnostics)
            );

        return MetadataReference.CreateFromImage(stream.ToArray());
    }

    /// <summary>直接の派生の数を記録する generator が足す source</summary>
    /// <param name="source">閉じた型を宣言する C# source</param>
    /// <returns>generator が足した source</returns>
    internal static string SubtypeCountSource(string source)
    {
        Compilation compilation = Compilation(
            LibraryAssemblyName(),
            [source, ClosedAttributeSource],
            [],
            LanguageVersion.Latest
        );
        var result = CSharpGeneratorDriver
            .Create(new ClosedSubtypeCountGenerator())
            .RunGenerators(compilation)
            .GetRunResult();
        return result.GeneratedTrees.Single().ToString();
    }

    /// <summary>指定した ID の抑止されていない診断</summary>
    /// <param name="diagnostics">検査結果の診断</param>
    /// <param name="id">探す診断の ID</param>
    /// <returns>抑止されていない診断</returns>
    internal static ImmutableArray<Diagnostic> Active(
        ImmutableArray<Diagnostic> diagnostics,
        string id
    ) => [.. diagnostics.Where(diagnostic => diagnostic.Id == id && !diagnostic.IsSuppressed)];

    /// <summary>指定した ID の抑止された診断</summary>
    /// <param name="diagnostics">検査結果の診断</param>
    /// <param name="id">探す診断の ID</param>
    /// <returns>抑止された診断</returns>
    internal static ImmutableArray<Diagnostic> Suppressed(
        ImmutableArray<Diagnostic> diagnostics,
        string id
    ) => [.. diagnostics.Where(diagnostic => diagnostic.Id == id && diagnostic.IsSuppressed)];

    /// <summary>別 assembly ごとに異なる assembly 名</summary>
    /// <returns>同じ検査で参照する別 assembly どうしで重ならない名前</returns>
    private static string LibraryAssemblyName() => $"closed-type-library-{Guid.NewGuid():N}";

    /// <summary>nullable を有効にした compilation の構築</summary>
    /// <param name="name">assembly 名</param>
    /// <param name="sources">C# source</param>
    /// <param name="references">追加で参照する assembly</param>
    /// <param name="languageVersion">source の言語の版</param>
    /// <returns>構築した compilation</returns>
    private static CSharpCompilation Compilation(
        string name,
        string[] sources,
        MetadataReference[] references,
        LanguageVersion languageVersion
    )
    {
        var parseOptions = new CSharpParseOptions(languageVersion);
        return CSharpCompilation.Create(
            name,
            [.. sources.Select(source => CSharpSyntaxTree.ParseText(source, parseOptions))],
            CompilationReferences.Platform.AddRange(references),
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable
            )
        );
    }
}
