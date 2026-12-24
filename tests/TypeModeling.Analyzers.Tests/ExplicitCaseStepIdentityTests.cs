using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static TypeModeling.Analyzers.Tests.ExplicitCaseFixture;

namespace TypeModeling.Analyzers.Tests;

/// <summary>部分値を取り出す段の同一視による別の case が挙げた payload の保護</summary>
public sealed class ExplicitCaseStepIdentityTests
{
    /// <summary>組の要素・手書きの Deconstruct・隠蔽した property を持つ宣言の組</summary>
    private const string Declarations = """

        internal record Base(PaymentState State);

        internal record Box(object Value);

        internal sealed record Crate(object Value) : Box(Value);

        internal sealed class Pair
        {
            public void Deconstruct(out PaymentState first, out int second)
            {
                first = new PaymentState.Pending();
                second = 0;
            }

            public void Deconstruct(out PaymentState first, out int second, out int third)
            {
                first = new PaymentState.Pending();
                second = 0;
                third = 0;
            }
        }

        internal record Plain
        {
            public PaymentState State { get; init; } = new PaymentState.Pending();
        }

        internal sealed record Shadow(PaymentState State, int Count) : Plain
        {
            public new PaymentState State { get; init; } = State;
        }
        """;

    /// <summary>一つの switch 文への診断</summary>
    /// <param name="parameter">switch の入力の型と名前 value</param>
    /// <param name="labels">case の label</param>
    /// <returns>抑止された診断を含む全ての診断</returns>
    private static Task<ImmutableArray<Diagnostic>> RunSwitch(
        string parameter,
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
                    internal static int Describe({{parameter}})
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

    /// <summary>同じ位置の組の要素と member を別の値とする判定</summary>
    /// <returns>組の要素と member の分離の検証の完了</returns>
    [Test]
    public async Task A_tuple_element_and_a_member_at_the_same_index_are_different_values()
    {
        var diagnostics = await RunSwitch(
            "object value",
            "case System.ValueTuple<PaymentState, int> (PaymentState.Pending, _)",
            "case Base { State: var state }"
        );

        await Assert.That(Flagged(diagnostics)).IsEmpty();
        await Assert.That(CompilerErrors(diagnostics)).IsEmpty();
    }

    /// <summary>重なりうる別の型から読んだ組の要素の同じ親の組の要素と同じ位置での同一視</summary>
    /// <param name="reader">挙げた case と同じ要素を受け取る case</param>
    /// <returns>組の要素の同一視の一貫性の検証の完了</returns>
    [Test]
    [Arguments("case { Value: System.ValueTuple<PaymentState, string> (var state, _) }")]
    [Arguments("case Crate { Value: System.ValueTuple<PaymentState, string> (var state, _) }")]
    public async Task Tuple_elements_are_identified_by_position_under_overlapping_parents(
        string reader
    )
    {
        var diagnostics = await RunSwitch(
            "Box value",
            "case { Value: System.ValueTuple<PaymentState, int> (PaymentState.Pending, _) }",
            reader
        );

        await Assert.That(Flagged(diagnostics)).IsEquivalentTo(["var state"]);
        await Assert.That(CompilerErrors(diagnostics)).IsEmpty();
    }

    /// <summary>同じ Deconstruct の引数だけを同じ値とする判定</summary>
    /// <param name="reader">挙げた case の後の引数を受け取る case</param>
    /// <param name="flagged">報告される pattern</param>
    /// <returns>Deconstruct の overload の分離の検証の完了</returns>
    /// <remarks>挙げた位置を明示せず全体で受け取る case としてのその case の報告
    /// 理由: 別の overload の引数が別の位置であること</remarks>
    [Test]
    [Arguments("case (var state, _)", new[] { "var state" })]
    [Arguments("case (var state, _, _)", new[] { "(var state, _, _)" })]
    public async Task Only_the_same_Deconstruct_shares_its_arguments(
        string reader,
        string[] flagged
    )
    {
        var diagnostics = await RunSwitch("Pair value", "case (PaymentState.Pending, _)", reader);

        await Assert.That(Flagged(diagnostics)).IsEquivalentTo(flagged);
        await Assert.That(CompilerErrors(diagnostics)).IsEmpty();
    }

    /// <summary>ItemN の property pattern と位置の pattern が同じ組の要素を指すこと</summary>
    /// <returns>既定の field 名と要素の位置の対応の検証の完了</returns>
    [Test]
    public async Task A_default_field_name_and_a_position_denote_the_same_tuple_element()
    {
        var diagnostics = await RunSwitch(
            "Box value",
            "case { Value: System.ValueTuple<int, PaymentState> { Item2: PaymentState.Pending } }",
            "case { Value: System.ValueTuple<int, PaymentState> (_, var state) }"
        );

        await Assert.That(Flagged(diagnostics)).IsEquivalentTo(["var state"]);
        await Assert.That(CompilerErrors(diagnostics)).IsEmpty();
    }

    /// <summary>八要素の組の Rest の要素でない member としての読み取り</summary>
    /// <returns>組の要素に対応しない field の検証の完了</returns>
    [Test]
    public async Task The_Rest_field_of_a_long_tuple_is_read_as_a_member()
    {
        var diagnostics = await RunSwitch(
            "(int A, int B, int C, int D, int E, int F, int G, PaymentState H) value",
            "case { H: PaymentState.Pending }",
            "case { Rest.Item1: PaymentState.Settled }",
            "case { H: var h }"
        );

        // Rest を組の要素として探し続けたときの要素の範囲の外の読み取りによる analyzer の失敗
        await Assert.That(Flagged(diagnostics)).Contains("var h");
        await Assert.That(CompilerErrors(diagnostics)).IsEmpty();
    }

    /// <summary>基底の property でなく自動生成 Deconstruct が読む property を指す record の位置の pattern</summary>
    /// <returns>隠蔽した property への対応の検証の完了</returns>
    [Test]
    public async Task A_positional_record_pattern_reads_the_hiding_property()
    {
        var diagnostics = await RunSwitch(
            "Shadow value",
            "case (PaymentState.Pending, _)",
            "case { State: var state }"
        );

        await Assert.That(Flagged(diagnostics)).IsEquivalentTo(["var state"]);
        await Assert.That(CompilerErrors(diagnostics)).IsEmpty();
    }

    /// <summary>not の内側で挙げた case の別の case が明示した同じ位置の保護としての default への波及</summary>
    /// <returns>同じ位置を一つの節にまとめる判定の検証の完了</returns>
    [Test]
    public async Task A_case_named_under_not_protects_the_position_that_another_case_reveals()
    {
        var diagnostics = await RunSwitch(
            "Base value",
            "case { State: null }",
            "case not { State: PaymentState.Pending }",
            "default"
        );

        await Assert
            .That(Flagged(diagnostics))
            .IsEquivalentTo(["PaymentState.Pending", "default:"]);
        await Assert.That(CompilerErrors(diagnostics)).IsEmpty();
    }
}
