using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;

namespace TypeModeling.Analysis.Tests;

/// <summary>扱わない値を残す switch による TreatWarningsAsErrors の無い利用側の build の既定の失敗</summary>
[NotInParallel]
public sealed class MissingCaseErrorTests
{
    /// <summary>二つの case を持つ閉じた class と値を取りこぼす switch 式と switch 文</summary>
    private const string MissingCaseSource = """
        namespace TypeModeling.Domain
        {
            [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Enum)]
            public sealed class ClosedAttribute : System.Attribute;

            [System.AttributeUsage(System.AttributeTargets.Assembly, AllowMultiple = true)]
            public sealed class ClosedSubtypeCountAttribute(System.Type closedType, int directSubtypeCount) : System.Attribute
            {
                public System.Type ClosedType { get; } = closedType;
                public int DirectSubtypeCount { get; } = directSubtypeCount;
            }
        }

        namespace Fixture.Consumer
        {
            [TypeModeling.Domain.Closed]
            public abstract class Shape
            {
                private Shape() { }

                public sealed class Circle : Shape;

                public sealed class Square : Shape;
            }

            public enum Color
            {
                Red,
            }

            public static class Describe
            {
                public static string ClosedClass(Shape shape) =>
                    shape switch
                    {
                        Shape.Circle => "circle",
                    };

                public static string UnnamedEnumValue(Color color) =>
                    color switch
                    {
                        Color.Red => "red",
                    };

                public static string GuardedRemainder(bool value, bool flag) =>
                    value switch
                    {
                        true => "yes",
                        false when flag => "no",
                    };

                public static string ThrowingDefault(Shape shape)
                {
                    switch (shape)
                    {
                        case Shape.Circle:
                            return "circle";
                        default:
                            throw new System.InvalidOperationException();
                    }
                }
            }
        }
        """;

    /// <summary>compiler の CS8509・CS8524・CS8846 と TYPMOD025 が error になり TYPMOD022 にならないこと</summary>
    /// <param name="id">error になる診断の ID</param>
    /// <returns>確認の完了</returns>
    [Test]
    [Arguments("CS8509")]
    [Arguments("CS8524")]
    [Arguments("CS8846")]
    [Arguments("TYPMOD025")]
    [Verifies(
        typeof(ExhaustivenessCapabilities),
        nameof(ExhaustivenessCapabilities.SwitchExpression)
    )]
    [Verifies(
        typeof(ExhaustivenessCapabilities),
        nameof(ExhaustivenessCapabilities.ThrowingDefaultStatement)
    )]
    public async Task A_switch_that_misses_a_value_fails_the_build(string id)
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteSource(MissingCaseSource);

        var result = await fixture.BuildAsync();

        await Assert.That(result.Reports(id)).IsTrue().Because(result.Describe());
        await Assert.That(result.Reports("TYPMOD022")).IsFalse().Because(result.Describe());
    }

    /// <summary>全ての case を扱う switch 式での error に上げた CS8509 の suppressor による抑止と build の通過</summary>
    /// <returns>確認の完了</returns>
    [Test]
    [Verifies(
        typeof(ExhaustivenessCapabilities),
        nameof(ExhaustivenessCapabilities.SwitchExpression)
    )]
    public async Task A_switch_that_handles_every_case_builds()
    {
        using var fixture = new ConsumerFixture();
        fixture.WriteSource(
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
                            };
                    }
                }
                """
        );

        var result = await fixture.BuildAsync();

        await Assert.That(result.Succeeded).IsTrue().Because(result.Describe());
    }
}
