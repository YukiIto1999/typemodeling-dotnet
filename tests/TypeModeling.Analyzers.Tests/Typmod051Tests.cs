using Microsoft.CodeAnalysis;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static TypeModeling.Analyzers.Tests.ValueObjectGeneratorDiagnosticFixture;

namespace TypeModeling.Analyzers.Tests;

/// <summary>複数 field の値オブジェクトの property の名前にならない Parse の引数の生成時診断</summary>
public sealed class Typmod051Tests
{
    /// <summary>property の名前にならない引数の指摘と生成の省略</summary>
    /// <param name="parameters">Range の Parse の引数</param>
    /// <param name="parameter">指す引数</param>
    /// <param name="reason">期待する理由</param>
    [Test]
    [Arguments("int range, int high", "range", "property 'Range' は型の名前と同じ")]
    [Arguments(
        "int low, int equals",
        "equals",
        "property 'Equals' は生成するか object から継ぐ member と同じ名前"
    )]
    [Arguments(
        "int low, int deconstruct",
        "deconstruct",
        "property 'Deconstruct' は生成するか object から継ぐ member と同じ名前"
    )]
    [Arguments("int low, int Low", "Low", "property 'Low' は引数 'low' の property と同じ名前")]
    public async Task Typmod051_reports_a_parameter_that_cannot_be_a_property(
        string parameters,
        string parameter,
        string reason
    )
    {
        var result = RunGenerator(
            $$"""
            using TypeModeling.Domain;

            namespace Probe;

            [ValueObject]
            public sealed partial class Range
            {
                public static Result<Range, string> Parse({{parameters}}) => throw null!;
            }
            """
        );

        var diagnostic = result.GeneratorDiagnostics.Single();
        var tree = diagnostic.Location.SourceTree
            ?? throw new InvalidOperationException("TYPMOD051 が引数の宣言を指していない。");
        var text = await tree.GetTextAsync(CancellationToken.None);
        await Assert.That(diagnostic.Id).IsEqualTo("TYPMOD051");
        await Assert.That(diagnostic.Severity).IsEqualTo(DiagnosticSeverity.Error);
        await Assert
            .That(
                diagnostic.Descriptor.Title.ToString(
                    System.Globalization.CultureInfo.InvariantCulture
                )
            )
            .IsEqualTo("複数 field の値オブジェクトの、property の名前にならない Parse の引数");
        await Assert.That(text.ToString(diagnostic.Location.SourceSpan)).IsEqualTo(parameter);
        await Assert
            .That(diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture))
            .IsEqualTo(
                $"値オブジェクト 'Range' の Parse の引数 '{parameter}' から作る {reason}。引数の名前を変える。"
            );
        await Assert.That(result.GeneratedSources).IsEmpty();
    }

    /// <summary>名前が property になる複数 field の class と struct の生成</summary>
    /// <param name="declaration">Range の宣言の頭</param>
    [Test]
    [Arguments("public sealed partial class Range")]
    [Arguments("public readonly partial struct Range")]
    public async Task Typmod051_does_not_report_and_generates_for_distinct_field_names(
        string declaration
    )
    {
        var result = RunGenerator(
            $$"""
            #nullable enable
            using TypeModeling.Domain;

            namespace Probe;

            [ValueObject]
            {{declaration}}
            {
                public static Result<Range, string> Parse(int low, int @int, string? label) => throw null!;

                public int Width => High - Low;

                public int High => Int;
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
