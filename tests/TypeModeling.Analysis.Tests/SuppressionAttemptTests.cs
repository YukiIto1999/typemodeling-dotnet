using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;

namespace TypeModeling.Analysis.Tests;

/// <summary>source の #pragma と SuppressMessage で TypeModeling の診断を弱めても、build が TYPMOD022 で失敗すること</summary>
/// <remarks>旧 AnalyzerAttachmentPragmaTests の性質に当たる。SuppressMessage は旧 test に無い</remarks>
[NotInParallel]
[Verifies(typeof(AnalysisIntegrityCapabilities), nameof(AnalysisIntegrityCapabilities.UnweakenedDiagnostics))]
public sealed class SuppressionAttemptTests
{
    /// <summary>TypeModeling の診断を無効にする #pragma warning disable が、restore の有無によらず build を TYPMOD022 で失敗させること</summary>
    /// <param name="directive">source の末尾に足す directive</param>
    [Test]
    [Arguments("#pragma warning disable TYPMOD002")]
    [Arguments("#pragma warning disable TYPMOD003")]
    [Arguments("#pragma warning disable")]
    [Arguments(
        "#pragma warning disable TYPMOD002\nnamespace Fixture.Consumer { internal sealed class Scoped; }\n#pragma warning restore TYPMOD002"
    )]
    public async Task A_disabling_pragma_fails_the_build(string directive)
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteSource(
            ConsumerFixture.CleanSource
                + "\n"
                + directive
                + "\nnamespace Fixture.Consumer { internal sealed class Probe; }\n"
        );

        var result = await fixture.BuildAsync();

        await Assert.That(result.Reports("TYPMOD022")).IsTrue().Because(result.Describe());
    }

    /// <summary>#pragma の wildcard は compiler が解釈しないので、違反の診断が error のまま失敗すること</summary>
    [Test]
    public async Task A_pragma_wildcard_does_not_hide_a_violation()
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteSource("#pragma warning disable TYPMOD*\n" + ConsumerFixture.ViolatingSource);

        var result = await fixture.BuildAsync();

        await Assert.That(result.Reports("TYPMOD003")).IsTrue().Because(result.Describe());
    }

    /// <summary>コメントと無効な記述、TypeModeling 以外の診断の #pragma は許し、build が成功すること</summary>
    [Test]
    public async Task Inactive_lookalikes_and_other_pragmas_are_accepted()
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteSource(
            """
            // #pragma warning disable TYPMOD002
            #if false
            #pragma warning disable TYPMOD003
            #endif
            #pragma warning disable CS1591
            namespace Fixture.Consumer { internal sealed class Scoped; }
            #pragma warning restore CS1591
            """
        );
        fixture.WriteFile(
            "consumer/.editorconfig",
            "root = true\n\n# dotnet_diagnostic.TYPMOD*.severity = none\n[DoesNotMatch.cs]\ndotnet_diagnostic.TYPMOD003.severity = none\n"
        );

        var result = await fixture.BuildAsync();

        await Assert.That(result.Succeeded).IsTrue().Because(result.Describe());
    }

    /// <summary>assembly に付けても member に付けても、TypeModeling の診断の SuppressMessage が build を TYPMOD022 で失敗させること</summary>
    /// <param name="attribute">source の先頭に置く属性と、それを付ける宣言</param>
    [Test]
    [Arguments(
        "[assembly: System.Diagnostics.CodeAnalysis.SuppressMessage(\"TypeModeling\", \"TYPMOD003\")]"
    )]
    [Arguments(
        "[assembly: System.Diagnostics.CodeAnalysis.SuppressMessage(\"TypeModeling\", \"TYPMOD003\", Scope = \"type\", Target = \"~T:Fixture.Consumer.Scoped\")]"
    )]
    [Arguments(
        "namespace Fixture.Consumer { [System.Diagnostics.CodeAnalysis.SuppressMessage(\"TypeModeling\", \"TYPMOD003\")] internal sealed class Scoped; }"
    )]
    public async Task A_SuppressMessage_fails_the_build(string attribute)
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteSource(attribute + "\n" + ConsumerFixture.CleanSource);

        var result = await fixture.BuildAsync();

        await Assert.That(result.Reports("TYPMOD022")).IsTrue().Because(result.Describe());
    }
}
