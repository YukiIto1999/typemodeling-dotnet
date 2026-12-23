using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;

namespace TypeModeling.Analysis.Tests;

/// <summary>TypeModeling の診断の重大度を上げる設定が build に効き TYPMOD022 にならないこと</summary>
[NotInParallel]
[Verifies(
    typeof(AnalysisIntegrityCapabilities),
    nameof(AnalysisIntegrityCapabilities.SeverityConfiguration)
)]
public sealed class SeverityRaisingTests
{
    /// <summary>MustUse の値を捨てる source
    /// 既定では TYPMOD017 の warning の対象</summary>
    private const string DiscardingSource = """
        namespace TypeModeling.Domain
        {
            [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Method)]
            public sealed class MustUseAttribute : System.Attribute;
        }

        namespace Fixture.Consumer
        {
            [TypeModeling.Domain.MustUse]
            public sealed class Receipt;

            public static class Till
            {
                public static Receipt Issue() => new Receipt();

                public static void Run()
                {
                    Issue();
                }
            }
        }
        """;

    /// <summary>case を挙げずに残りを受ける arm
    /// 既定で無効の TYPMOD021 の報告の対象</summary>
    private const string CatchAllSource =
        ConsumerFixture.CleanSource
        + """


            namespace Fixture.Consumer
            {
                public static class Describe
                {
                    public static string Run(Shape shape) =>
                        shape switch
                        {
                            Shape.Circle => "circle",
                            _ => "other",
                        };
                }
            }
            """;

    /// <summary>editorconfig が既定より上げた重大度での診断の error としての build の失敗</summary>
    /// <param name="setting">editorconfig の [Source.cs] の section に書く設定</param>
    /// <param name="id">error になる診断の ID</param>
    [Test]
    [Arguments("dotnet_diagnostic.TYPMOD017.severity = error", "TYPMOD017")]
    [Arguments("dotnet_analyzer_diagnostic.category-TypeModeling.severity = error", "TYPMOD017")]
    [Arguments("dotnet_diagnostic.TYPMOD021.severity = error", "TYPMOD021")]
    public async Task An_editorconfig_that_raises_a_diagnostic_fails_the_build(
        string setting,
        string id
    )
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteFile("consumer/.editorconfig", $"root = true\n\n[Source.cs]\n{setting}\n");
        fixture.WriteSource(id == "TYPMOD021" ? CatchAllSource : DiscardingSource);

        var result = await fixture.BuildAsync();

        await Assert.That(result.Reports(id)).IsTrue().Because(result.Describe());
        await Assert.That(result.Reports("TYPMOD022")).IsFalse().Because(result.Describe());
    }

    /// <summary>project の property で warning を error に上げたときの診断の error としての build の失敗</summary>
    /// <param name="property">project に足す property</param>
    [Test]
    [Arguments("<WarningsAsErrors>$(WarningsAsErrors);TYPMOD017</WarningsAsErrors>")]
    [Arguments("<TreatWarningsAsErrors>true</TreatWarningsAsErrors>")]
    public async Task A_project_property_that_raises_warnings_fails_the_build(string property)
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteProject($"<PropertyGroup>{property}</PropertyGroup>");
        fixture.WriteSource(DiscardingSource);

        var result = await fixture.BuildAsync();

        await Assert.That(result.Reports("TYPMOD017")).IsTrue().Because(result.Describe());
        await Assert.That(result.Reports("TYPMOD022")).IsFalse().Because(result.Describe());
    }
}
