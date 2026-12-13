using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static TypeModeling.Analyzers.Tests.ExplicitCaseFixture;

namespace TypeModeling.Analyzers.Tests;

/// <summary>値を作り替える変換と否定の pattern を区別した、payload への到達の診断</summary>
public sealed class ExplicitCaseConversionReachTests
{
    /// <summary>派生、interface、利用者定義の変換を持つ宣言の組</summary>
    private const string Declarations = """

        internal record Base(PaymentState State);

        internal sealed record Derived(PaymentState State, int Extra) : Base(State);

        internal interface IStamped
        {
            PaymentState State { get; }
        }

        internal sealed record Stamp
        {
            public PaymentState State { get; init; } = new PaymentState.Pending();
        }

        internal sealed record Coin
        {
            public PaymentState State { get; init; } = new PaymentState.Pending();

            public static implicit operator Voucher(Coin coin) => new();
        }

        internal sealed record Voucher;
        """;

    /// <summary>一つの switch 文への診断</summary>
    /// <param name="signature">型引数と引数と制約を含む method の宣言の後半</param>
    /// <param name="labels">case の label</param>
    /// <returns>抑止された診断を含む全ての診断</returns>
    private static Task<ImmutableArray<Diagnostic>> RunSwitch(
        string signature,
        params string[] labels
    )
    {
        var sections = string.Join(
            "\n",
            labels.Select((label, index) => $"            {label}: result = {index + 1}; break;")
        );
        return RunClosed(
            Payment()
                + Declarations
                + $$"""

                internal static class Handler
                {
                    internal static int Describe{{signature}}
                    {
                        var result = 0;
                        switch (value)
                        {
                {{sections}}
                        }

                        return result;
                    }
                }
                """
        );
    }

    /// <summary>派生型を除く否定の case による payload の隠蔽の拒否と、null だけを受け取る否定の許可</summary>
    /// <returns>否定の受理範囲の検証の完了</returns>
    [Test]
    public async Task A_negated_derived_type_hides_the_payload_but_a_negated_input_type_does_not()
    {
        var diagnostics = await RunSwitch(
            "(Base value)",
            "case not Base",
            "case { State: PaymentState.Pending }",
            "case not Derived"
        );

        await Assert.That(Flagged(diagnostics)).IsEquivalentTo(["not Derived"]);
        await Assert.That(CompilerErrors(diagnostics)).IsEmpty();
    }

    /// <summary>否定の内側の論理積が payload を明示する場合の、否定全体の隠蔽としての不報告</summary>
    /// <returns>否定の内側で明示した部分値の検証の完了</returns>
    [Test]
    public async Task A_negated_conjunction_that_names_the_payload_is_judged_by_the_named_payload()
    {
        var diagnostics = await RunSwitch(
            "(Base value)",
            "case { State: PaymentState.Pending }",
            "case not ({ State: PaymentState.Settled } and Derived)"
        );

        await Assert.That(Flagged(diagnostics)).IsEquivalentTo(["PaymentState.Settled"]);
        await Assert.That(CompilerErrors(diagnostics)).IsEmpty();
    }

    /// <summary>組の型の case と、利用者定義の変換先の型の case による、組でない値の payload の不到達</summary>
    /// <param name="branch">payload を持つ型の case</param>
    /// <param name="unrelated">payload を持つ型の値と同じ値になれない型の case</param>
    /// <returns>値を作り替える変換の除外の検証の完了</returns>
    [Test]
    [Arguments("Base { State: PaymentState.Pending }", "System.ValueTuple<int, int>")]
    [Arguments("Coin { State: PaymentState.Pending }", "Voucher")]
    public async Task A_type_that_cannot_hold_the_same_value_does_not_hide_the_payload(
        string branch,
        string unrelated
    )
    {
        var diagnostics = await RunSwitch(
            "(object value)",
            $"case {branch}",
            $"case {unrelated}",
            "default"
        );

        await Assert.That(Flagged(diagnostics)).IsEquivalentTo(["default:"]);
        await Assert.That(CompilerErrors(diagnostics)).IsEmpty();
    }

    /// <summary>型引数の位置での、制約から重ならない型の case も payload を隠しうるものとしての拒否</summary>
    /// <returns>型引数の保守的な重なりの検証の完了</returns>
    [Test]
    public async Task A_type_case_on_a_type_parameter_is_rejected_regardless_of_the_constraint()
    {
        var diagnostics = await RunSwitch(
            "<T>(T value) where T : IStamped",
            "case { State: PaymentState.Pending }",
            "case Stamp"
        );

        await Assert.That(Flagged(diagnostics)).IsEquivalentTo(["Stamp"]);
        await Assert.That(CompilerErrors(diagnostics)).IsEmpty();
    }
}
