using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Analysis.Tests;

/// <summary>この repository のテストの project が読むテストメソッドの名前だけに絞った CA1707 の抑止</summary>
/// <remarks>tests/TypeModeling.TestNames を analyzer として読む project の build での SDK の CA1707 に当てた確認</remarks>
[NotInParallel]
public sealed class TestNameSuppressionTests
{
    /// <summary>TUnit のテスト属性と名前だけ同じ属性とヘルパーのメソッドを持つ利用側の source</summary>
    private const string ConsumerSource = """
        namespace TUnit.Core
        {
            [System.AttributeUsage(System.AttributeTargets.Method)]
            public abstract class BaseTestAttribute : System.Attribute;

            [System.AttributeUsage(System.AttributeTargets.Method)]
            public sealed class TestAttribute : BaseTestAttribute;
        }

        namespace Fixture.Consumer.Lookalike
        {
            [System.AttributeUsage(System.AttributeTargets.Method)]
            public sealed class TestAttribute : System.Attribute;
        }

        namespace Fixture.Consumer
        {
            public static class Spec
            {
                [TUnit.Core.Test]
                public static void A_test_name_is_a_sentence() { }

                [Lookalike.Test]
                public static void Look_alike_test_name() { }

                public static void Helper_name() { }
            }
        }
        """;

    /// <summary>TUnit のテスト属性を付けたメソッドの名前だけの抑止
    /// ヘルパーと名前だけ同じ属性のメソッドの名前の error の残存</summary>
    [Test]
    public async Task Only_the_names_of_TUnit_test_methods_escape_CA1707()
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteProject(
            $"""
            <PropertyGroup>
              <AnalysisLevel>latest-recommended</AnalysisLevel>
              <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
            </PropertyGroup>
            <ItemGroup>
              <ProjectReference Include="{Path.Combine(
                fixture.Checkout,
                "tests",
                "TypeModeling.TestNames",
                "TypeModeling.TestNames.csproj"
            )}"
                                OutputItemType="Analyzer"
                                ReferenceOutputAssembly="false" />
            </ItemGroup>
            """
        );
        fixture.WriteSource(ConsumerSource);

        var result = await fixture.BuildAsync();

        await Assert
            .That(
                result.Errors.Where(error =>
                    error.StartsWith("error CA1707:", StringComparison.Ordinal)
                )
            )
            .IsEquivalentTo([
                "error CA1707: Remove the underscores from member name Fixture.Consumer.Spec.Look_alike_test_name() (https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca1707)",
                "error CA1707: Remove the underscores from member name Fixture.Consumer.Spec.Helper_name() (https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca1707)",
            ])
            .Because(result.Describe());
    }
}
