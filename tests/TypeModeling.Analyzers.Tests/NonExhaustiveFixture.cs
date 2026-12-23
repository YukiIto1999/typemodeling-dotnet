using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Analyzers.Diagnostics.ExhaustiveStatement;
using TypeModeling.Analyzers.Diagnostics.ExplicitCase;
using TypeModeling.Analyzers.Diagnostics.NonExhaustive;
using TypeModeling.Analyzers.Diagnostics.UnreachableArm;
using TypeModeling.Analyzers.Suppression.Exhaustiveness;
using static TypeModeling.Analyzers.Tests.ClosedTypeDiagnosticFixture;

namespace TypeModeling.Analyzers.Tests;

/// <summary>NonExhaustive を付けた型の診断の実行基盤と検査対象の source</summary>
internal static class NonExhaustiveFixture
{
    /// <summary>NonExhaustive 属性の宣言</summary>
    internal const string AttributeSource = """
        namespace TypeModeling.Domain
        {
            [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Struct | System.AttributeTargets.Enum, Inherited = false)]
            public sealed class NonExhaustiveAttribute : System.Attribute { }
        }
        """;

    /// <summary>非網羅の閉じた class と閉じた enum と構造体に当たる型の宣言</summary>
    internal const string TypesSource = """
        namespace Library
        {
            [TypeModeling.Domain.Closed, TypeModeling.Domain.NonExhaustive]
            public abstract class Event { }
            public sealed class Started : Event { }
            public sealed class Stopped : Event { }

            [TypeModeling.Domain.Closed, TypeModeling.Domain.NonExhaustive]
            public enum Level { Low, High }

            [TypeModeling.Domain.NonExhaustive]
            public class Options
            {
                public Options(string name) => Name = name;
                public string Name { get; }
                public static Options Default => new Options("default");
                public void Deconstruct(out string name) => name = Name;
            }

            [TypeModeling.Domain.NonExhaustive]
            public sealed record Settings(string Name, int Size)
            {
                public static Settings Create(string name) => new Settings(name, 1);
            }
        }
        """;

    /// <summary>非網羅の型を別の assembly に置いた解析</summary>
    /// <param name="source">検査対象の C# source</param>
    /// <returns>抑止された診断を含む全ての診断</returns>
    internal static Task<ImmutableArray<Diagnostic>> RunForeign(string source) =>
        Analyze(source, Library(TypesSource + AttributeSource));

    /// <summary>照合と構築の analyzer と網羅の suppressor を当てた解析
    /// TYPMOD021 の有効化</summary>
    /// <param name="source">検査対象の C# source</param>
    /// <param name="references">追加で参照する assembly</param>
    /// <returns>抑止された診断を含む全ての診断</returns>
    internal static async Task<ImmutableArray<Diagnostic>> Analyze(
        string source,
        params MetadataReference[] references
    )
    {
        var compilation = ClosedCompilation(source, references);
        compilation = compilation.WithOptions(
            compilation.Options.WithSpecificDiagnosticOptions(
                compilation.Options.SpecificDiagnosticOptions.SetItem(
                    "TYPMOD021",
                    ReportDiagnostic.Warn
                )
            )
        );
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
                new UnreachableArmAnalyzer(),
                new ExhaustiveStatementAnalyzer(),
                new ExplicitCaseAnalyzer(),
                new NonExhaustiveMatchAnalyzer(),
                new NonExhaustiveConstructionAnalyzer(),
            ],
            options
        );

        return await withAnalyzers.GetAllDiagnosticsAsync().WithoutAnalyzerFailures();
    }

    /// <summary>抑止されていない診断が指す source の文字列</summary>
    /// <param name="diagnostics">検査結果の診断</param>
    /// <param name="id">探す診断の ID</param>
    /// <returns>診断の位置の source の文字列</returns>
    internal static IEnumerable<string> Flagged(
        ImmutableArray<Diagnostic> diagnostics,
        string id
    ) =>
        Active(diagnostics, id)
            .Select(diagnostic =>
                diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)
            );

    /// <summary>抑止されていないエラー</summary>
    /// <param name="diagnostics">検査結果の診断</param>
    /// <returns>エラーの重大度の診断</returns>
    internal static IEnumerable<Diagnostic> Errors(ImmutableArray<Diagnostic> diagnostics) =>
        diagnostics.Where(diagnostic =>
            diagnostic.Severity == DiagnosticSeverity.Error && !diagnostic.IsSuppressed
        );
}
