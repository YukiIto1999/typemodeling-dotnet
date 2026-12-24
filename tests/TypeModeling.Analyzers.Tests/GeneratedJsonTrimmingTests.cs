using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Analyzers.Tests;

/// <summary>生成した JSON の converter を持つ project の trim と AOT の publish の確認</summary>
public sealed class GeneratedJsonTrimmingTests
{
    /// <summary>trim か AOT で動く保証の無い method の属性</summary>
    private static readonly string[] Unsafe =
    [
        "RequiresUnreferencedCodeAttribute",
        "RequiresDynamicCodeAttribute",
    ];

    /// <summary>生成した converter が trim と AOT で警告になる method を呼ばないこと</summary>
    /// <param name="parameters">Parse の引数の宣言</param>
    [Test]
    [Arguments("int raw")]
    [Arguments("string raw")]
    [Arguments("int low, string? label")]
    public async Task Converters_call_no_method_that_trimming_warns_about(string parameters)
    {
        var result = ValueObjectGeneratorDiagnosticFixture.RunGenerator(
            $$"""
            #nullable enable
            using TypeModeling.Domain;

            namespace Probe;

            public sealed record ValidationFailure;

            [ValueObject]
            public sealed partial class Positive
            {
                public static Result<Positive, ValidationFailure> Parse({{parameters}}) => throw null!;
            }
            """
        );

        var calls = result
            .GeneratedSources.SelectMany(source => Calls(result.Compilation, source.SyntaxTree))
            .ToArray();

        await Assert.That(calls.Select(call => call.Name)).Contains("Deserialize");
        await Assert.That(calls.Select(call => call.Name)).Contains("Serialize");
        await Assert.That(calls.Where(IsUnsafe).Select(call => call.ToDisplayString())).IsEmpty();
    }

    /// <summary>source が呼ぶ method</summary>
    /// <param name="compilation">生成した source を含む compilation</param>
    /// <param name="tree">生成した source の木</param>
    /// <returns>呼び出しごとの解決した method</returns>
    private static IEnumerable<IMethodSymbol> Calls(Compilation compilation, SyntaxTree tree)
    {
        var model = compilation.GetSemanticModel(tree);
        return tree.GetRoot()
            .DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Select(call => model.GetSymbolInfo(call).Symbol)
            .OfType<IMethodSymbol>();
    }

    /// <summary>trim か AOT で動く保証の無い method か</summary>
    /// <param name="method">呼ばれる method</param>
    /// <returns>そう示す属性を持つか</returns>
    private static bool IsUnsafe(IMethodSymbol method) =>
        method.GetAttributes().Any(attribute => Unsafe.Contains(attribute.AttributeClass?.Name));
}
