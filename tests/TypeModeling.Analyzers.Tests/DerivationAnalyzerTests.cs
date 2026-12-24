using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.Derivation;
using static TypeModeling.Analyzers.Tests.ValueObjectGeneratorDiagnosticFixture;

namespace TypeModeling.Analyzers.Tests;

/// <summary>値オブジェクトの検証の入口から順序の基底値を決める TYPMOD055 の検査</summary>
public sealed class DerivationAnalyzerTests
{
    /// <summary>順序の無い基底値だけの指摘
    /// Parse が定まらないときの TYPMOD002 への委任</summary>
    [Test]
    public async Task Only_an_unordered_underlying_value_of_a_unique_Parse_is_reported()
    {
        var generated = RunGenerator(
            """
            using TypeModeling.Domain;
            namespace TypeModeling.Domain
            {
                public sealed class ValueObjectAttribute : System.Attribute;
                public sealed class ComparableAttribute : System.Attribute;
            }
            public sealed class Payload;
            [ValueObject, Comparable]
            public sealed partial class Unordered
            {
                public static Result<Unordered, string> Parse(Payload input) => throw new System.NotImplementedException();
            }
            [ValueObject, Comparable]
            public readonly partial struct Ordered
            {
                public static Result<Ordered, string> Parse(int number) => throw new System.NotImplementedException();
            }
            [ValueObject, Comparable]
            public sealed partial class Ambiguous
            {
                public static Result<Ambiguous, string> Parse(Payload first) => throw new System.NotImplementedException();
                public static Result<Ambiguous, string> Parse(int second) => throw new System.NotImplementedException();
            }
            """
        );

        var diagnostics = await generated
            .Compilation.WithAnalyzers([new DerivationAnalyzer()])
            .GetAnalyzerDiagnosticsAsync();
        var diagnostic = diagnostics.Single();
        await Assert.That(diagnostic.Id).IsEqualTo("TYPMOD055");
        var tree = diagnostic.Location.SourceTree
            ?? throw new InvalidOperationException("TYPMOD055 が基底値の宣言を指していない。");
        var text = await tree.GetTextAsync(CancellationToken.None);
        await Assert.That(text.ToString(diagnostic.Location.SourceSpan)).IsEqualTo("input");
    }
}
