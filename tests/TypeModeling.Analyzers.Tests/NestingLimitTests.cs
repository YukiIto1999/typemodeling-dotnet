using TUnit.Core;
using static TypeModeling.Analyzers.Tests.ExhaustivenessAssertions;

namespace TypeModeling.Analyzers.Tests;

/// <summary>入れ子の深さの上限を超える pattern と組の式での例外を出さない保守的な網羅の判定</summary>
public sealed class NestingLimitTests
{
    /// <summary>上限を十分に超える入れ子の深さ</summary>
    private const int Deep = 300;

    /// <summary>閉じた型とそれを入れ子に持つ型の宣言</summary>
    private const string Declarations = """
        using TypeModeling.Domain;

        namespace Probe;

        [Closed]
        public abstract record PaymentState
        {
            private PaymentState() { }
            public sealed record Pending : PaymentState;
            public sealed record Settled : PaymentState;
        }

        public sealed record Order(PaymentState State, int Code)
        {
            public Order? Next { get; init; }
        }
        """;

    /// <summary>深い property pattern の arm を持つ switch 式の網羅の警告を抑止しない扱い</summary>
    [Test]
    public Task A_deep_property_pattern_keeps_the_switch_not_exhaustive() =>
        AssertNotExhaustive(
            Declarations
                + $$"""
                internal static class Handler
                {
                    internal static int Describe(Order order) => order switch
                    {
                        { State: PaymentState.Pending } => 1,
                        { State: PaymentState.Settled } => 2,
                        {{Nest("{ Next: ", "{ Code: 0 }", " }")}} => 3,
                    };
                }
                """
        );

    /// <summary>長い or の連なりを持つ switch 式の網羅の警告を抑止しない扱い</summary>
    [Test]
    public Task A_long_or_chain_keeps_the_switch_not_exhaustive() =>
        AssertNotExhaustive(
            Declarations
                + $$"""
                internal static class Handler
                {
                    internal static int Describe(Order order) => order switch
                    {
                        { State: PaymentState.Pending } => 1,
                        { State: PaymentState.Settled } => 2,
                        { Code: {{string.Join(" or ", Enumerable.Range(0, Deep))}} } => 3,
                    };
                }
                """
        );

    /// <summary>深く入れ子にした組の式を入力に持つ switch 式の網羅の警告を抑止しない扱い</summary>
    [Test]
    public Task A_deep_tuple_keeps_the_switch_not_exhaustive() =>
        AssertNotExhaustive(
            Declarations
                + $$"""
                internal static class Handler
                {
                    internal static int Describe(PaymentState state) => {{Nest(
                    "(",
                    "state",
                    ", 0)"
                )}} switch
                    {
                        {{Nest("(", "PaymentState.Pending", ", _)")}} => 1,
                        {{Nest("(", "PaymentState.Settled", ", _)")}} => 2,
                    };
                }
                """
        );

    /// <summary>上限より浅い入れ子での閉じた型の網羅の判定</summary>
    [Test]
    public Task A_shallow_nesting_keeps_the_switch_exhaustive() =>
        AssertExhaustive(
            Declarations
                + $$"""
                internal static class Handler
                {
                    internal static int Describe(Order order) => order switch
                    {
                        {{Nest("{ Next: ", "{ State: PaymentState.Pending }", " }", 8)}} => 1,
                        {{Nest("{ Next: ", "{ State: PaymentState.Settled }", " }", 8)}} => 2,
                        {{string.Join(
                    ",\n",
                    Enumerable.Range(1, 8).Select(depth =>
                        Nest("{ Next: ", "null", " }", depth) + " => 0"
                    )
                )}},
                    };
                }
                """
        );

    /// <summary>内側の source を前と後ろで包んだ入れ子</summary>
    /// <param name="before">一段の前に置く source</param>
    /// <param name="inner">最も内側の source</param>
    /// <param name="after">一段の後ろに置く source</param>
    /// <param name="depth">包む段の数</param>
    /// <returns>入れ子にした source</returns>
    private static string Nest(string before, string inner, string after, int depth = Deep) =>
        string.Concat(Enumerable.Repeat(before, depth))
        + inner
        + string.Concat(Enumerable.Repeat(after, depth));
}
