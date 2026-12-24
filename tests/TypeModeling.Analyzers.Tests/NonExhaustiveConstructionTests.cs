using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static TypeModeling.Analyzers.Tests.NonExhaustiveFixture;

namespace TypeModeling.Analyzers.Tests;

/// <summary>外の assembly で NonExhaustive を付けた型の構築と分解の禁止</summary>
public sealed class NonExhaustiveConstructionTests
{
    /// <summary>外の構造体に当たる型の構築・with・位置の pattern・分解・派生の報告</summary>
    [Test]
    public async Task Foreign_construction_and_deconstruction_are_reported()
    {
        var diagnostics = await RunForeign(
            """
            using Library;

            sealed class Custom : Options
            {
                public Custom() : base("custom") { }
            }

            static class Probe
            {
                static object Build(Settings settings, Options options)
                {
                    var created = new Options("a");
                    Options targetTyped = new("b");
                    var copy = settings with { Size = 2 };
                    var (name, size) = settings;
                    return options is Options(var n) ? n : copy;
                }
            }
            """
        );

        await Assert
            .That(Flagged(diagnostics, "TYPMOD035"))
            .IsEquivalentTo([
                "Options",
                "new Options(\"a\")",
                "new(\"b\")",
                "settings with { Size = 2 }",
                "var (name, size) = settings",
                "(var n)",
            ]);
    }

    /// <summary>定義した assembly が用意した生成の member と property の参照を許すこと</summary>
    [Test]
    public async Task Foreign_factories_and_property_patterns_are_accepted()
    {
        var diagnostics = await RunForeign(
            """
            using Library;

            static class Probe
            {
                static bool Check() =>
                    Options.Default is { Name: "default" } && Settings.Create("a") is { Size: 1 };
            }
            """
        );

        await Assert.That(Flagged(diagnostics, "TYPMOD035")).IsEmpty();
        await Assert.That(Errors(diagnostics)).IsEmpty();
    }
}
