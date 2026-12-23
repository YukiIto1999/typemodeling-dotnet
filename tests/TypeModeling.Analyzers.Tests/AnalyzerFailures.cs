using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;

namespace TypeModeling.Analyzers.Tests;

/// <summary>analyzer の例外を診断の欠落として見逃さないための検査</summary>
internal static class AnalyzerFailures
{
    /// <summary>analyzer か suppressor の例外を報告する診断の ID</summary>
    private const string AnalyzerExceptionId = "AD0001";

    /// <summary>analyzer の例外があれば test を落とす診断の取得</summary>
    /// <param name="run">analyzer を当てた診断の取得</param>
    /// <returns>analyzer の例外を含まない診断</returns>
    /// <exception cref="InvalidOperationException">analyzer が例外で止まった場合</exception>
    /// <remarks>例外の警告の AD0001 への変換と止まった analyzer の診断の欠落
    /// そのときに診断が無いことを確かめる test が通ってしまう危険</remarks>
    internal static async Task<ImmutableArray<Diagnostic>> WithoutAnalyzerFailures(
        this Task<ImmutableArray<Diagnostic>> run
    )
    {
        var diagnostics = await run;
        var failures = diagnostics
            .Where(diagnostic => diagnostic.Id == AnalyzerExceptionId)
            .Select(diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture))
            .ToArray();
        return failures.Length == 0
            ? diagnostics
            : throw new InvalidOperationException(
                "analyzer が例外で止まった: " + string.Join(Environment.NewLine, failures)
            );
    }
}
