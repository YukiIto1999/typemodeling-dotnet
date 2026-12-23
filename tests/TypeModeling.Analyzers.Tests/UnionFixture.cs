using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Analyzers.Diagnostics.UnionType;
using TypeModeling.Analyzers.Diagnostics.UnreachableArm;
using TypeModeling.Analyzers.Generation.Union;
using TypeModeling.Analyzers.Suppression.Exhaustiveness;

namespace TypeModeling.Analyzers.Tests;

/// <summary>union の生成と診断と抑止の実行基盤</summary>
internal static class UnionFixture
{
    /// <summary>union の generator を通した compilation への analyzer と suppressor の適用</summary>
    /// <param name="source">検査対象の C# source</param>
    /// <param name="languageVersion">検査対象の言語版</param>
    /// <returns>compiler と analyzer の全ての診断と抑止された診断</returns>
    internal static async Task<ImmutableArray<Diagnostic>> Run(
        string source,
        LanguageVersion languageVersion = LanguageVersion.CSharp14
    )
    {
        var compilation = Generate(source, languageVersion);
        var options = new CompilationWithAnalyzersOptions(
            new AnalyzerOptions([]),
            onAnalyzerException: null,
            concurrentAnalysis: false,
            logAnalyzerExecutionTime: false,
            reportSuppressedDiagnostics: true
        );
        var withAnalyzers = compilation.WithAnalyzers(
            [new ExhaustivenessSuppressor(), new UnionTypeAnalyzer(), new UnreachableArmAnalyzer()],
            options
        );

        return await withAnalyzers.GetAllDiagnosticsAsync().WithoutAnalyzerFailures();
    }

    /// <summary>union の generator が足した source</summary>
    /// <param name="source">検査対象の C# source</param>
    /// <param name="languageVersion">検査対象の言語版</param>
    /// <returns>generator が足した source の連結</returns>
    internal static string GeneratedSource(
        string source,
        LanguageVersion languageVersion = LanguageVersion.CSharp14
    )
    {
        var generated = Generate(source, languageVersion)
            .SyntaxTrees.Skip(1)
            .Select(tree => tree.ToString());
        return string.Join(Environment.NewLine, generated);
    }

    /// <summary>union の generator が足した source の file 名</summary>
    /// <param name="source">検査対象の C# source</param>
    /// <returns>generator が足した source の file 名</returns>
    internal static IEnumerable<string> GeneratedFileNames(string source) =>
        Generate(source, LanguageVersion.CSharp14)
            .SyntaxTrees.Skip(1)
            .Select(tree => Path.GetFileName(tree.FilePath));

    /// <summary>compiler が UnionAttribute を持つ型を言語の版を問わず union 型として検査するか</summary>
    /// <remarks>C# 15 を知る Roslyn(5.12 で観測)の CS9385 と CS9386
    /// そのときの analyzer の同じ規則の TYPMOD012 と TYPMOD013 の不出力</remarks>
    internal static bool CompilerChecksUnionTypes { get; } =
        Enum.IsDefined(typeof(LanguageVersion), (LanguageVersion)1500);

    /// <summary>union 構築子の欠落を報告する診断の ID</summary>
    internal static string MissingCreationMemberId =>
        CompilerChecksUnionTypes ? "CS9385" : "TYPMOD012";

    /// <summary>union の Value の欠落を報告する診断の ID</summary>
    internal static string MissingValueId => CompilerChecksUnionTypes ? "CS9386" : "TYPMOD013";

    /// <summary>エラーの重大度の診断</summary>
    /// <param name="diagnostics">検査結果の診断</param>
    /// <returns>エラーの診断</returns>
    internal static ImmutableArray<Diagnostic> Errors(ImmutableArray<Diagnostic> diagnostics) =>
        [.. diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)];

    /// <summary>union の generator を通した compilation の構築</summary>
    /// <param name="source">検査対象の C# source</param>
    /// <param name="languageVersion">検査対象の言語版</param>
    /// <returns>生成 source を含む compilation</returns>
    internal static Compilation Generate(string source, LanguageVersion languageVersion)
    {
        var parseOptions = new CSharpParseOptions(languageVersion);
        var compilation = CSharpCompilation.Create(
            $"union-probe-{Guid.NewGuid():N}",
            [CSharpSyntaxTree.ParseText(source, parseOptions)],
            CompilationReferences.Platform,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: languageVersion >= LanguageVersion.CSharp8
                    ? NullableContextOptions.Enable
                    : NullableContextOptions.Disable
            )
        );
        CSharpGeneratorDriver
            .Create([new UnionGenerator().AsSourceGenerator()], parseOptions: parseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var generated, out _);
        return generated;
    }
}
