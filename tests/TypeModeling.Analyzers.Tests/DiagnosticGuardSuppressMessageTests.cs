using System.Globalization;
using Microsoft.CodeAnalysis;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.Guard;
using static TypeModeling.Analyzers.Tests.DiagnosticGuardFixture;

namespace TypeModeling.Analyzers.Tests;

/// <summary>SuppressMessage と UnconditionalSuppressMessage による TypeModeling の診断を弱める記述の検出</summary>
public sealed class DiagnosticGuardSuppressMessageTests
{
    /// <summary>assembly と module に付けた SuppressMessage の検出</summary>
    /// <param name="attribute">assembly に付ける属性</param>
    /// <param name="expected">期待する message</param>
    /// <remarks>Scope と Target で範囲を絞った属性の報告
    /// 理由: その範囲で診断が消えること</remarks>
    [Test]
    [Arguments(
        "SuppressMessage(\"TypeModeling\", \"TYPMOD003\")",
        "assembly の SuppressMessage が 'TYPMOD003' を抑止している"
    )]
    [Arguments(
        "SuppressMessage(\"TypeModeling\", \"TYPMOD003:ClosedMustBeAbstract\")",
        "assembly の SuppressMessage が 'TYPMOD003' を抑止している"
    )]
    [Arguments(
        "SuppressMessage(\"TypeModeling\", \"TYPMOD003\", Scope = \"Module\")",
        "assembly の SuppressMessage が 'TYPMOD003' を抑止している"
    )]
    [Arguments(
        "SuppressMessage(\"TypeModeling\", \"TYPMOD003\", Scope = \"type\", Target = \"~T:Scoped\")",
        "assembly の SuppressMessage が 'TYPMOD003' を抑止している"
    )]
    [Arguments(
        "SuppressMessage(\"TypeModeling\", \"TYPMOD003\", Scope = \"namespace\")",
        "assembly の SuppressMessage が 'TYPMOD003' を抑止している"
    )]
    [Arguments(
        "UnconditionalSuppressMessage(\"TypeModeling\", \"TYPMOD003\")",
        "assembly の UnconditionalSuppressMessage が 'TYPMOD003' を抑止している"
    )]
    public async Task An_assembly_SuppressMessage_is_reported(string attribute, string expected)
    {
        var messages = await Messages(
            $$"""
            using System.Diagnostics.CodeAnalysis;

            [assembly: {{attribute}}]

            class Scoped;
            """
        );

        await Assert.That(messages).IsEquivalentTo([expected]);
    }

    /// <summary>module を対象にする SuppressMessage の検出とその属性の位置への報告</summary>
    [Test]
    public async Task A_module_SuppressMessage_is_reported_at_the_attribute()
    {
        var diagnostics = await Run(
            """
            using System.Diagnostics.CodeAnalysis;

            [module: SuppressMessage("TypeModeling", "TYPMOD003")]
            """,
            new GuardSettings()
        );

        var diagnostic = diagnostics.Single();
        await Assert
            .That(diagnostic.GetMessage(CultureInfo.InvariantCulture))
            .IsEqualTo("assembly の SuppressMessage が 'TYPMOD003' を抑止している");
        await Assert
            .That(await Reported(diagnostic))
            .IsEqualTo("SuppressMessage(\"TypeModeling\", \"TYPMOD003\")");
    }

    /// <summary>型・member・引数に付けた SuppressMessage と UnconditionalSuppressMessage の検出</summary>
    /// <remarks>位置でも名前でも渡せる checkId</remarks>
    [Test]
    public async Task A_member_SuppressMessage_is_reported_at_the_attribute()
    {
        var diagnostics = await Run(
            """
            using System.Diagnostics.CodeAnalysis;

            [SuppressMessage("TypeModeling", "TYPMOD004")]
            class Scoped
            {
                [UnconditionalSuppressMessage("TypeModeling", checkId: "TYPMOD005")]
                void M([SuppressMessage(category: "TypeModeling", "TYPMOD006", Justification = "x")] int value) { }
            }
            """,
            new GuardSettings()
        );

        var reported = diagnostics
            .Where(diagnostic => diagnostic.Id == DiagnosticGuardAnalyzer.DiagnosticId)
            .OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start)
            .ToArray();
        await Assert
            .That(
                reported.Select(diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture))
            )
            .IsEquivalentTo([
                "Source.cs の 3 行目の SuppressMessage が 'TYPMOD004' を抑止している",
                "Source.cs の 6 行目の UnconditionalSuppressMessage が 'TYPMOD005' を抑止している",
                "Source.cs の 7 行目の SuppressMessage が 'TYPMOD006' を抑止している",
            ]);
        await Assert
            .That(await Reported(reported[0]))
            .IsEqualTo("SuppressMessage(\"TypeModeling\", \"TYPMOD004\")");
    }

    /// <summary>TYPMOD022 自身を挙げる member の SuppressMessage のその範囲の外への報告</summary>
    /// <remarks>理由: 範囲の中への報告ではその属性が自分の報告と隣の抑止の報告を消す結果</remarks>
    [Test]
    public async Task A_member_SuppressMessage_of_the_guard_is_reported_outside_its_scope()
    {
        var diagnostics = await Run(
            """
            using System.Diagnostics.CodeAnalysis;

            [SuppressMessage("TypeModeling", "TYPMOD022")]
            [SuppressMessage("TypeModeling", "TYPMOD004")]
            class Scoped;
            """,
            new GuardSettings()
        );

        var diagnostic = diagnostics.Single(diagnostic =>
            diagnostic.Id == DiagnosticGuardAnalyzer.DiagnosticId
        );
        await Assert
            .That(diagnostic.GetMessage(CultureInfo.InvariantCulture))
            .IsEqualTo("Source.cs の 3 行目の SuppressMessage が 'TYPMOD022' を抑止している");
        await Assert.That(diagnostic.Location).IsEqualTo(Location.None);
    }

    /// <summary>TypeModeling の診断を抑止しない属性の許可</summary>
    [Test]
    public async Task Suppressions_of_other_diagnostics_are_accepted()
    {
        var messages = await Messages(
            """
            using System.Diagnostics.CodeAnalysis;

            [assembly: SuppressMessage("Documentation", "CS1591")]
            [assembly: SuppressMessage("TypeModeling", "TYPMOD021")]
            [assembly: Unrelated("TypeModeling", "TYPMOD007")]

            [System.AttributeUsage(System.AttributeTargets.All)]
            sealed class UnrelatedAttribute(string category, string checkId) : System.Attribute;

            [SuppressMessage("Documentation", "CS1591")]
            [Unrelated("TypeModeling", "TYPMOD004")]
            class Scoped;
            """
        );

        await Assert.That(messages).IsEmpty();
    }

    /// <summary>診断の位置にある source の文字列</summary>
    /// <param name="diagnostic">source の位置を持つ診断</param>
    /// <returns>報告した範囲の文字列</returns>
    private static async Task<string> Reported(Diagnostic diagnostic)
    {
        var tree = diagnostic.Location.SourceTree
            ?? throw new InvalidOperationException("the diagnostic has no source tree");
        var text = await tree.GetTextAsync(CancellationToken.None);
        return text.ToString(diagnostic.Location.SourceSpan);
    }
}
