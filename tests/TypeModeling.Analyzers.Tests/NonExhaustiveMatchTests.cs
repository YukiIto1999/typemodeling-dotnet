using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static TypeModeling.Analyzers.Tests.ClosedTypeDiagnosticFixture;
using static TypeModeling.Analyzers.Tests.NonExhaustiveFixture;

namespace TypeModeling.Analyzers.Tests;

/// <summary>外の assembly で NonExhaustive を付けた型の照合の残りの arm の要求</summary>
public sealed class NonExhaustiveMatchTests
{
    /// <summary>知っている case を全て扱う外の非網羅の型の switch 式の報告</summary>
    [Test]
    public async Task A_foreign_switch_expression_naming_every_case_needs_a_remainder()
    {
        var diagnostics = await RunForeign(
            """
            using Library;

            static class Probe
            {
                static int Describe(Event e) => e switch { Started _ => 1, Stopped _ => 2 };
                static int Describe(Level level) => level switch { Level.Low => 1, Level.High => 2 };
                static int Pair(Event e, bool flag) => (e, flag) switch
                {
                    (Started _, true) => 1,
                    (Started _, false) => 2,
                    (Stopped _, _) => 3,
                };
            }
            """
        );

        await Assert
            .That(Flagged(diagnostics, "TYPMOD034"))
            .IsEquivalentTo(["switch", "switch", "switch"]);
        await Assert
            .That(Active(diagnostics, "CS8509").Concat(Active(diagnostics, "CS8524")))
            .IsEmpty();
    }

    /// <summary>残りの arm を持つ外の非網羅の型の照合の不報告
    /// 残りの arm を到達できないとしない扱い</summary>
    [Test]
    public async Task A_foreign_match_with_a_remainder_is_accepted_and_the_remainder_is_reachable()
    {
        var diagnostics = await RunForeign(
            """
            using Library;

            static class Probe
            {
                static int Describe(Event e) => e switch { Started _ => 1, Stopped _ => 2, _ => 0 };
                static int Describe(Level level) => level switch { Level.Low => 1, Level.High => 2, _ => 0 };
                static int Pair(Event e, bool flag) => (e, flag) switch
                {
                    (Started _, _) => 1,
                    (Stopped _, _) => 2,
                    (_, _) => 0,
                };
                static int Statement(Event e)
                {
                    switch (e)
                    {
                        case Started _: return 1;
                        case Stopped _: return 2;
                        default: return 0;
                    }
                }
            }
            """
        );

        await Assert.That(Flagged(diagnostics, "TYPMOD034")).IsEmpty();
        await Assert.That(Flagged(diagnostics, "TYPMOD006")).IsEmpty();
        await Assert.That(Flagged(diagnostics, "TYPMOD021")).IsEmpty();
        await Assert.That(Errors(diagnostics)).IsEmpty();
    }

    /// <summary>default の無い switch 文が外の非網羅の型の全ての case を挙げることの報告</summary>
    [Test]
    public async Task A_foreign_switch_statement_naming_every_case_without_default_needs_a_remainder()
    {
        var diagnostics = await RunForeign(
            """
            using Library;

            static class Probe
            {
                static int Statement(Level level)
                {
                    switch (level)
                    {
                        case Level.Low: return 1;
                        case Level.High: return 2;
                    }

                    return 0;
                }
            }
            """
        );

        await Assert.That(Flagged(diagnostics, "TYPMOD034")).IsEquivalentTo(["switch"]);
    }

    /// <summary>知っている case が欠けた照合の網羅の欠落としての compiler の報せ
    /// 残りの arm の不要求</summary>
    [Test]
    public async Task A_foreign_match_missing_a_known_case_keeps_the_missing_case_error()
    {
        var diagnostics = await RunForeign(
            """
            using Library;

            static class Probe
            {
                static int Describe(Event e) => e switch { Started _ => 1 };
            }
            """
        );

        await Assert.That(Flagged(diagnostics, "TYPMOD034")).IsEmpty();
        await Assert.That(Active(diagnostics, "CS8509")).IsNotEmpty();
    }

    /// <summary>定義した assembly の中での NonExhaustive を付けた型の全ての case での網羅</summary>
    [Test]
    public async Task The_defining_assembly_matches_exhaustively_without_a_remainder()
    {
        var diagnostics = await Analyze(
            TypesSource
                + AttributeSource
                + """

                static class Probe
                {
                    static int Describe(Library.Event e) => e switch { Library.Started _ => 1, Library.Stopped _ => 2 };
                    static Library.Options Make() => new Library.Options("a");
                }
                """
        );

        await Assert.That(Flagged(diagnostics, "TYPMOD034")).IsEmpty();
        await Assert.That(Flagged(diagnostics, "TYPMOD035")).IsEmpty();
        await Assert.That(Errors(diagnostics)).IsEmpty();
    }
}
