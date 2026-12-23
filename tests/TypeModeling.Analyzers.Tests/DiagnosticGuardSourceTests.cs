using System.Globalization;
using Microsoft.CodeAnalysis;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.Guard;
using static TypeModeling.Analyzers.Tests.DiagnosticGuardFixture;

namespace TypeModeling.Analyzers.Tests;

/// <summary>source の中の #pragma による TypeModeling の診断を弱める記述の検出</summary>
public sealed class DiagnosticGuardSourceTests
{
    /// <summary>TypeModeling の診断を無効にする #pragma warning disable の検出</summary>
    /// <param name="directive">source の先頭に置く directive</param>
    /// <param name="expected">期待する message</param>
    /// <remarks>restore で範囲を閉じた #pragma の報告
    /// 理由: その範囲で診断が消えること</remarks>
    [Test]
    [Arguments(
        "#pragma warning disable TYPMOD003",
        "Source.cs の #pragma warning disable が 'TYPMOD003' を無効にしている"
    )]
    [Arguments(
        "#pragma warning disable CS1591, TYPMOD003",
        "Source.cs の #pragma warning disable が 'TYPMOD003' を無効にしている"
    )]
    [Arguments(
        "#pragma warning disable TYPMOD*",
        "Source.cs の #pragma warning disable が 'TYPMOD*' を無効にしている"
    )]
    [Arguments(
        "#pragma warning disable TYPMOD003 // disable until restore is possible",
        "Source.cs の #pragma warning disable が 'TYPMOD003' を無効にしている"
    )]
    [Arguments(
        "#pragma warning disable TYPMOD003\nclass Scoped;\n#pragma warning restore TYPMOD003",
        "Source.cs の #pragma warning disable が 'TYPMOD003' を無効にしている"
    )]
    [Arguments(
        "#pragma warning disable",
        "Source.cs の #pragma warning disable が全ての診断を無効にしている"
    )]
    [Arguments(
        "#pragma warning disable//TYPMOD003",
        "Source.cs の #pragma warning disable が全ての診断を無効にしている"
    )]
    [Arguments(
        "#pragma warning disable\nclass Scoped;\n#pragma warning restore",
        "Source.cs の #pragma warning disable が全ての診断を無効にしている"
    )]
    public async Task A_disabling_pragma_is_reported(string directive, string expected)
    {
        var messages = await Messages(directive + "\nclass C;\n");

        await Assert.That(messages).IsEquivalentTo([expected]);
    }

    /// <summary>有効でない記述と TypeModeling の診断を無効にしない #pragma の許可</summary>
    /// <remarks>既定で無効の TYPMOD021 の無効化の許可
    /// 理由: 利用側が有効にしていないだけの状態</remarks>
    [Test]
    public async Task Inactive_lookalikes_and_other_pragmas_are_accepted()
    {
        var messages = await Messages(
            """
            // #pragma warning disable TYPMOD003
            #if false
            #pragma warning disable TYPMOD004
            #endif
            #pragma warning disable CS1591
            class Unrelated;
            #pragma warning disable CS1591 // TYPMOD003 // TYPMOD004
            class Commented;
            #pragma warning // disable
            class MissingKeyword;
            #pragma warning restore TYPMOD003
            class RestoreOnly;
            #pragma warning disable TYPMOD021
            class OptIn;
            """
        );

        await Assert.That(messages).IsEmpty();
    }

    /// <summary>一つの #pragma が無効にする複数の ID の書いた順によらない ID 順の報告</summary>
    [Test]
    public async Task Disabled_identifiers_are_reported_in_identifier_order()
    {
        var diagnostics = await Run(
            "#pragma warning disable TYPMOD004, TYPMOD003\nclass C;\n",
            new GuardSettings()
        );

        var reported = string.Join(
            "\n",
            diagnostics
                .Where(diagnostic => diagnostic.Id == DiagnosticGuardAnalyzer.DiagnosticId)
                .Select(diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture))
        );

        await Assert
            .That(reported)
            .IsEqualTo(
                "Source.cs の #pragma warning disable が 'TYPMOD003' を無効にしている\n"
                    + "Source.cs の #pragma warning disable が 'TYPMOD004' を無効にしている"
            );
    }

    /// <summary>同じ ID を無効にする #pragma の directive ごとの報告</summary>
    [Test]
    public async Task Each_disabling_pragma_is_reported_at_its_directive()
    {
        var diagnostics = await Run(
            """
            #pragma warning disable TYPMOD003
            class A;
            #pragma warning restore TYPMOD003
            #pragma warning disable TYPMOD003
            class B;
            """,
            new GuardSettings()
        );

        var lines = diagnostics
            .Where(diagnostic => diagnostic.Id == DiagnosticGuardAnalyzer.DiagnosticId)
            .Select(diagnostic => diagnostic.Location.GetLineSpan().StartLinePosition.Line)
            .Order();
        await Assert.That(lines).IsEquivalentTo([0, 3]);
    }

    /// <summary>設定で変えられない検出の診断</summary>
    [Test]
    public async Task The_guard_diagnostic_is_not_configurable()
    {
        var rule = new DiagnosticGuardAnalyzer().SupportedDiagnostics.Single();

        await Assert.That(rule.CustomTags).Contains(WellKnownDiagnosticTags.NotConfigurable);
        await Assert.That(rule.DefaultSeverity).IsEqualTo(DiagnosticSeverity.Error);
        await Assert.That(rule.IsEnabledByDefault).IsTrue();
    }
}
