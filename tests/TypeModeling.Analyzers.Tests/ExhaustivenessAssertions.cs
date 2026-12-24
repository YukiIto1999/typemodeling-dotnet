using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using static TypeModeling.Analyzers.Tests.ClosedTypeDiagnosticFixture;

namespace TypeModeling.Analyzers.Tests;

/// <summary>switch 式の網羅の判定の検証</summary>
internal static class ExhaustivenessAssertions
{
    /// <summary>網羅していない switch 式の compiler 診断の ID</summary>
    private static readonly string[] NotExhaustiveIds = ["CS8509", "CS8524", "CS8846"];

    /// <summary>analyzer か suppressor の例外を報告する診断の ID</summary>
    private const string AnalyzerExceptionId = "AD0001";

    /// <summary>エラーの無い compile と C# 15 と同じ網羅の判定と網羅の診断の全ての抑止</summary>
    /// <param name="source">検査対象の C# source</param>
    /// <param name="references">追加で参照する assembly</param>
    /// <returns>検証の完了</returns>
    internal static async Task AssertExhaustive(
        string source,
        params Microsoft.CodeAnalysis.MetadataReference[] references
    )
    {
        var diagnostics = await Run(source, references);
        var reported = NotExhaustiveIds
            .SelectMany(id => diagnostics.Where(diagnostic => diagnostic.Id == id))
            .ToArray();

        await Assert.That(reported).IsNotEmpty();
        await Assert.That(reported.Where(diagnostic => !diagnostic.IsSuppressed)).IsEmpty();
        await Assert.That(Active(diagnostics, AnalyzerExceptionId)).IsEmpty();
        await Assert
            .That(
                diagnostics.Where(diagnostic =>
                    diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error
                )
            )
            .IsEmpty();
    }

    /// <summary>C# 15 でも網羅でなく網羅していない警告が抑止されずに残ること</summary>
    /// <param name="source">検査対象の C# source</param>
    /// <param name="references">追加で参照する assembly</param>
    /// <returns>検証の完了</returns>
    /// <remarks>when だけが残りを扱う場合の ID の不問
    /// 理由: C# 15 の CS8846 に対する C# 14 以前の compiler の CS8509</remarks>
    internal static async Task AssertNotExhaustive(
        string source,
        params Microsoft.CodeAnalysis.MetadataReference[] references
    )
    {
        var diagnostics = await Run(source, references);

        await Assert.That(NotExhaustiveIds.SelectMany(id => Active(diagnostics, id))).IsNotEmpty();
        await Assert.That(Active(diagnostics, AnalyzerExceptionId)).IsEmpty();
    }
}
