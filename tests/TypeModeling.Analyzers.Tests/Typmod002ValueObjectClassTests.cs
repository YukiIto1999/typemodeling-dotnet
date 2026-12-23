using Microsoft.CodeAnalysis;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static TypeModeling.Analyzers.Tests.ValueObjectGeneratorDiagnosticFixture;

namespace TypeModeling.Analyzers.Tests;

/// <summary>sealed partial class と readonly partial struct の値オブジェクトの Parse 署名の生成時診断</summary>
public sealed class Typmod002ValueObjectClassTests
{
    /// <summary>新しい形が求める Parse の署名</summary>
    private const string Required =
        "public static Result<Positive, TFailure> Parse(TUnderlying value)（複数 field では Parse(T1 field1, T2 field2, …)）";

    /// <summary>基底値を一つに定められない Parse の生成時診断</summary>
    /// <param name="members">Positive に宣言する member</param>
    /// <param name="reason">期待する不適合理由</param>
    [Test]
    [Arguments("", "Parse が見つからない。")]
    [Arguments(
        """
        public static Result<Positive, ValidationFailure> Parse(int value) => throw null!;
        public static Result<Positive, ValidationFailure> Parse(long value) => throw null!;
        """,
        "Parse の署名に当たる method が 2 個あり、基底値の型が一つに定まらない。"
    )]
    [Arguments(
        "public Result<Positive, ValidationFailure> Parse(int value) => throw null!;",
        "Parse は static ではない。"
    )]
    [Arguments(
        "public static Result<Positive, ValidationFailure> Parse<T>(int value) => throw null!;",
        "Parse は型引数を持つ。"
    )]
    [Arguments(
        "private static Result<Positive, ValidationFailure> Parse(int value) => throw null!;",
        "Parse は public ではない。"
    )]
    [Arguments(
        "public static Result<Positive, ValidationFailure> Parse() => throw null!;",
        "Parse は引数を取らない。"
    )]
    [Arguments(
        "public static Result<Positive, ValidationFailure> Parse(in int value) => throw null!;",
        "Parse は値渡しでない引数を取る。"
    )]
    [Arguments(
        "public static Result<Positive, ValidationFailure> Parse(int low, ref int high) => throw null!;",
        "Parse は値渡しでない引数を取る。"
    )]
    [Arguments(
        "public static Result<int, ValidationFailure> Parse(int value) => throw null!;",
        "Parse の返却型 TypeModeling.Domain.Result<int, Probe.ValidationFailure> は Result<Positive, TFailure> ではない。"
    )]
    public async Task Typmod002_reports_a_Parse_that_does_not_fix_the_underlying_value(
        string members,
        string reason
    )
    {
        var result = RunGenerator(
            $$"""
            using TypeModeling.Domain;

            namespace Probe;

            public sealed record ValidationFailure;

            [ValueObject]
            public sealed partial class Positive
            {
                {{members}}
            }
            """
        );

        await AssertTypmod002(result, reason, Required);
    }

    /// <summary>Parse が基底値を一つに定める class と struct の生成</summary>
    /// <param name="declaration">Positive の宣言の頭</param>
    [Test]
    [Arguments("public sealed partial class Positive")]
    [Arguments("public readonly partial struct Positive")]
    public async Task Typmod002_does_not_report_and_generates_for_a_unique_Parse(string declaration)
    {
        var result = RunGenerator(
            $$"""
            using TypeModeling.Domain;

            namespace Probe;

            public sealed record ValidationFailure;

            [ValueObject]
            {{declaration}}
            {
                public static Result<Positive, ValidationFailure> Parse(int value) => throw null!;

                public static Positive Parse(string text) => throw null!;
            }
            """
        );

        await Assert.That(result.GeneratorDiagnostics).IsEmpty();
        await Assert.That(result.GeneratedSources.Length).IsEqualTo(1);
        await Assert
            .That(
                result
                    .Compilation.GetDiagnostics()
                    .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                    .Select(diagnostic => diagnostic.ToString())
            )
            .IsEmpty();
    }
}
