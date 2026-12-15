using System.Globalization;
using Microsoft.CodeAnalysis;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.Guard;
using static TypeModeling.Analyzers.Tests.DiagnosticGuardFixture;

namespace TypeModeling.Analyzers.Tests;

/// <summary>source の中の #pragma と SuppressMessage による、TypeModeling の診断を弱める記述の検出</summary>
public sealed class DiagnosticGuardSourceTests
{
    /// <summary>restore のない #pragma warning disable の検出</summary>
    /// <param name="directive">source の先頭に置く directive</param>
    /// <param name="expected">期待する message</param>
    [Test]
    [Arguments(
        "#pragma warning disable TYPMOD003",
        "Source.cs の #pragma warning disable が 'TYPMOD003' を restore なしに無効にしている"
    )]
    [Arguments(
        "#pragma warning disable CS1591, TYPMOD003",
        "Source.cs の #pragma warning disable が 'TYPMOD003' を restore なしに無効にしている"
    )]
    [Arguments(
        "#pragma warning disable TYPMOD*",
        "Source.cs の #pragma warning disable が 'TYPMOD*' を restore なしに無効にしている"
    )]
    [Arguments(
        "#pragma warning disable TYPMOD003 // disable until restore is possible",
        "Source.cs の #pragma warning disable が 'TYPMOD003' を restore なしに無効にしている"
    )]
    [Arguments(
        "#pragma warning disable TYPMOD003\n#pragma warning",
        "Source.cs の #pragma warning disable が 'TYPMOD003' を restore なしに無効にしている"
    )]
    [Arguments(
        "#pragma warning disable TYPMOD003\n#pragma warning // restore TYPMOD003",
        "Source.cs の #pragma warning disable が 'TYPMOD003' を restore なしに無効にしている"
    )]
    [Arguments(
        "#pragma warning disable",
        "Source.cs の #pragma warning disable に restore が無く、全ての診断が無効になる"
    )]
    [Arguments(
        "#pragma warning disable//TYPMOD003",
        "Source.cs の #pragma warning disable に restore が無く、全ての診断が無効になる"
    )]
    public async Task An_unrestored_pragma_is_reported(string directive, string expected)
    {
        var messages = await Messages(directive + "\nclass C;\n");

        await Assert.That(messages).IsEquivalentTo([expected]);
    }

    /// <summary>同じ file の中で restore する #pragma と、有効でない記述の許可</summary>
    [Test]
    public async Task A_scoped_pragma_and_inactive_lookalikes_are_accepted()
    {
        var messages = await Messages(
            """
            // #pragma warning disable TYPMOD003
            #if false
            #pragma warning disable TYPMOD004
            #endif
            #pragma warning disable TYPMOD003
            class Scoped;
            #pragma warning restore TYPMOD003
            #pragma warning disable
            class AllScoped;
            #pragma warning restore
            #pragma warning disable CS1591
            class Unrelated;
            #pragma warning disable TYPMOD005
            class BareRestored;
            #pragma warning restore
            #pragma warning disable CS1591 // TYPMOD003 // TYPMOD004
            class Commented;
            #pragma warning // disable
            class MissingKeyword;
            """
        );

        await Assert.That(messages).IsEmpty();
    }

    /// <summary>restore されない複数の ID の、書いた順によらない ID 順の報告</summary>
    [Test]
    public async Task Unrestored_identifiers_are_reported_in_identifier_order()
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
                "Source.cs の #pragma warning disable が 'TYPMOD003' を restore なしに無効にしている\n"
                    + "Source.cs の #pragma warning disable が 'TYPMOD004' を restore なしに無効にしている"
            );
    }

    /// <summary>別の ID を restore しても残る #pragma の検出</summary>
    [Test]
    public async Task Restoring_another_diagnostic_does_not_restore_a_disabled_one()
    {
        var messages = await Messages(
            """
            #pragma warning disable TYPMOD003, TYPMOD004
            class C;
            #pragma warning restore TYPMOD004
            """
        );

        await Assert
            .That(messages)
            .IsEquivalentTo([
                "Source.cs の #pragma warning disable が 'TYPMOD003' を restore なしに無効にしている",
            ]);
    }

    /// <summary>ID を無効にした後の、全ての診断を無効にする #pragma の検出</summary>
    /// <remarks>全ての診断を無効にしても、先に無効にした ID の restore を済ませたことにはならない</remarks>
    [Test]
    public async Task Disabling_everything_keeps_an_earlier_disabled_diagnostic()
    {
        var messages = await Messages(
            """
            #pragma warning disable TYPMOD003
            #pragma warning disable
            class C;
            """
        );

        await Assert
            .That(messages)
            .IsEquivalentTo([
                "Source.cs の #pragma warning disable が 'TYPMOD003' を restore なしに無効にしている",
                "Source.cs の #pragma warning disable に restore が無く、全ての診断が無効になる",
            ]);
    }

    /// <summary>assembly 全体を対象にする SuppressMessage の検出</summary>
    /// <param name="checkId">SuppressMessage の CheckId</param>
    [Test]
    [Arguments("TYPMOD003")]
    [Arguments("TYPMOD003:ClosedMustBeAbstract")]
    [Arguments("TYPMOD003\", Scope = \"Module")]
    public async Task An_assembly_wide_SuppressMessage_is_reported(string checkId)
    {
        var messages = await Messages(
            $$"""
            using System.Diagnostics.CodeAnalysis;

            [assembly: SuppressMessage("TypeModeling", "{{checkId}}")]
            """
        );

        await Assert
            .That(messages)
            .IsEquivalentTo(["assembly の SuppressMessage が 'TYPMOD003' を抑止している"]);
    }

    /// <summary>module を対象にする SuppressMessage の検出と、その属性の位置への報告</summary>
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
            .That(diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture))
            .IsEqualTo("assembly の SuppressMessage が 'TYPMOD003' を抑止している");
        var tree =
            diagnostic.Location.SourceTree
            ?? throw new InvalidOperationException("the diagnostic has no source tree");
        var text = await tree.GetTextAsync(CancellationToken.None);
        await Assert
            .That(text.ToString(diagnostic.Location.SourceSpan))
            .IsEqualTo("SuppressMessage(\"TypeModeling\", \"TYPMOD003\")");
    }

    /// <summary>範囲を絞った SuppressMessage と、無関係な診断の SuppressMessage の許可</summary>
    [Test]
    public async Task A_scoped_SuppressMessage_is_accepted()
    {
        var messages = await Messages(
            """
            using System.Diagnostics.CodeAnalysis;

            [assembly: SuppressMessage("TypeModeling", "TYPMOD003", Scope = "type", Target = "~T:Scoped")]
            [assembly: SuppressMessage("TypeModeling", "TYPMOD005", Target = "~T:Scoped")]
            [assembly: SuppressMessage("TypeModeling", "TYPMOD006", Scope = "namespace")]
            [assembly: SuppressMessage("Documentation", "CS1591")]
            [assembly: Unrelated("TypeModeling", "TYPMOD007")]

            [System.AttributeUsage(System.AttributeTargets.Assembly)]
            sealed class UnrelatedAttribute(string category, string checkId) : System.Attribute;

            [SuppressMessage("TypeModeling", "TYPMOD004")]
            class Scoped;
            """
        );

        await Assert.That(messages).IsEmpty();
    }

    /// <summary>検出の診断は設定で変えられない</summary>
    [Test]
    public async Task The_guard_diagnostic_is_not_configurable()
    {
        var rule = new Diagnostics.Guard.DiagnosticGuardAnalyzer().SupportedDiagnostics.Single();

        await Assert.That(rule.CustomTags).Contains(WellKnownDiagnosticTags.NotConfigurable);
        await Assert.That(rule.DefaultSeverity).IsEqualTo(DiagnosticSeverity.Error);
        await Assert.That(rule.IsEnabledByDefault).IsTrue();
    }
}
