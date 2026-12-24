using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static TypeModeling.Analyzers.Tests.ClosedTypeDiagnosticFixture;

namespace TypeModeling.Analyzers.Tests;

/// <summary>C# 15 の compiler が属性で閉じた型に出す網羅の診断を抑止する suppressor の抑止規則</summary>
/// <remarks>C# 15 の compiler が TypeModeling の [Closed] を閉じた型と見ないことによる suppressor の抑止での言語の closed と同じ網羅</remarks>
public sealed class CSharp15SuppressionTests
{
    /// <summary>C# 15 の言語の版</summary>
    private const LanguageVersion CSharp15 = (LanguageVersion)1500;

    /// <summary>属性で閉じた型と enum の宣言</summary>
    private const string Declarations = """
        using TypeModeling.Domain;

        namespace Probe;

        [Closed]
        public abstract record PaymentState
        {
            private PaymentState() { }
            public sealed record Pending : PaymentState;
            public sealed record Settled : PaymentState;
        }

        [Closed]
        public enum Light
        {
            Red,
            Green,
        }

        """;

    /// <summary>網羅の診断ごとの C# 15 での抑止規則の ID</summary>
    /// <param name="diagnosticId">compiler の網羅の診断の ID</param>
    /// <param name="suppressionId">抑止する TypeModeling の抑止規則の ID</param>
    /// <param name="handler">診断の出る switch 式を持つ source</param>
    [Test]
    [Arguments(
        "CS8509",
        "TYPMOD101",
        "internal static int Describe(PaymentState state) => state switch { PaymentState.Pending => 1, PaymentState.Settled => 2 };"
    )]
    [Arguments(
        "CS8524",
        "TYPMOD102",
        "internal static int Describe(Light light) => light switch { Light.Red => 1, Light.Green => 2 };"
    )]
    [Arguments(
        "CS8846",
        "TYPMOD103",
        "internal static int Describe(PaymentState state, bool flag) => state switch { { } when flag => 0, PaymentState.Pending => 1, PaymentState.Settled => 2 };"
    )]
    public async Task Exhaustive_switches_on_attribute_closed_types_are_suppressed_by_their_rule_in_CSharp15(
        string diagnosticId,
        string suppressionId,
        string handler
    )
    {
        await Assert.That(Enum.IsDefined(CSharp15)).IsTrue();

        var suppressions = await SuppressionIds(
            Declarations
                + $$"""
                internal static class Handler
                {
                    {{handler}}
                }
                """,
            CSharp15,
            diagnosticId
        );

        await Assert.That(suppressions).IsEquivalentTo([suppressionId]);
    }
}
