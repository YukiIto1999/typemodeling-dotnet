using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static TypeModeling.Analyzers.Tests.ValueObjectConstructionFixture;
using static TypeModeling.Analyzers.Tests.ValueObjectSources;

namespace TypeModeling.Analyzers.Tests;

/// <summary>値オブジェクトの構築のうち、Parse と他の型の new が許されることの確認</summary>
public sealed class ValueObjectCreateTests
{
    /// <summary>Parse の呼び出しと他の型の new を許す確認</summary>
    [Test]
    public async Task Parse_and_other_creations_are_not_rejected()
    {
        var analysis = await Observe(
            Declare(
                SealedPositive,
                """
                public static object Other() => new object();
                public static ValidationFailure Failure() => new ValidationFailure();
                public static System.Collections.Generic.List<Positive> Items() => new();
                """
            )
                + """

                public static class Consumer
                {
                    public static Result<Positive, ValidationFailure> Build(int raw) => Positive.Parse(raw);
                }
                """
        );

        await Assert.That(analysis.Result.GeneratedSources.Length).IsEqualTo(1);
        await Assert.That(analysis.Result.GeneratorDiagnostics).IsEmpty();
        await Assert.That(analysis.Diagnostics).IsEmpty();
        await AssertCompiles(analysis);
    }

    /// <summary>別の generator が通常の出力で足した、構築も書込も足さない member を許す確認</summary>
    [Test]
    public async Task Members_that_another_generator_adds_without_a_path_are_not_rejected()
    {
        var analysis = await Observe(
            Declare(SealedPositive),
            """
            namespace Probe;

            public sealed partial class Positive
            {
                public bool IsPositive => Value > 0;
                public static int Limit => 10;
            }
            """
        );

        await Assert.That(analysis.Result.GeneratedSources.Length).IsEqualTo(2);
        await Assert.That(analysis.Diagnostics).IsEmpty();
        await AssertCompiles(analysis);
    }
}
