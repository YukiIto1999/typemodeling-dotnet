using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;

namespace TypeModeling.Specification.Tests;

/// <summary>台帳が厳格な期待される失敗として働くことの確認</summary>
public sealed class PendingTests
{
    private static readonly Dictionary<string, PendingItem> Ledger = new[]
    {
        new PendingItem("a:failing", "S3", "未実装"),
        new PendingItem("a:passing", "S3", "未実装"),
        new PendingItem("a:gone", "S3", "未実装"),
        new PendingItem("a:cell/*@ns2.0", "S3", "未実装"),
        new PendingItem("b:other", "S4", "別の検査"),
    }.ToDictionary(item => item.Key);

    /// <summary>台帳の key と型に当たる key が全て失敗し台帳に無い key が通るときの食い違いの無さ</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Failures_listed_in_the_ledger_and_other_passes_agree() =>
        await Assert
            .That(
                Pending.Reconcile(
                    "a:",
                    Outcome(
                        [
                            "a:failing",
                            "a:passing",
                            "a:gone",
                            "a:cell/x@ns2.0",
                            "a:cell/y@ns2.0",
                            "a:cell/x@net10",
                            "a:fine",
                        ],
                        ["a:failing", "a:passing", "a:gone", "a:cell/x@ns2.0", "a:cell/y@ns2.0"]
                    ),
                    Ledger
                )
            )
            .IsEmpty();

    /// <summary>
    /// 台帳に無い失敗・台帳にあるのに通った key・型に当たるのに通った key・台帳にあるのに評価しなかった key の全ての報告
    /// 他の受け持ちの key の対象外
    /// </summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Unlisted_failures_listed_passes_and_unevaluated_keys_are_reported()
    {
        var mismatches = Pending.Reconcile(
            "a:",
            Outcome(
                ["a:failing", "a:passing", "a:new", "a:cell/x@ns2.0", "a:cell/y@ns2.0"],
                ["a:failing", "a:new", "a:cell/x@ns2.0"]
            ),
            Ledger
        );

        await Assert
            .That(mismatches.Select(mismatch => mismatch.Split(": ")[0]))
            .IsEquivalentTo(["a:cell/y@ns2.0", "a:gone", "a:new", "a:passing"]);
    }

    /// <summary>型の * の空を含む任意の文字列への当たりと型の他の部分の文字どおりの当たり</summary>
    /// <param name="pattern">台帳の型</param>
    /// <param name="key">検査の key</param>
    /// <param name="expected">当たるか</param>
    /// <returns>確認の完了</returns>
    [Test]
    [Arguments("a:*@ns2.0", "a:x@ns2.0", true)]
    [Arguments("a:*@ns2.0", "a:@ns2.0", true)]
    [Arguments("a:*@ns2.0", "a:x@net10", false)]
    [Arguments("a:*x*x", "a:x", false)]
    [Arguments("a:*x*x", "a:xyx", true)]
    [Arguments("a:x", "a:xy", false)]
    public async Task Patterns_match_any_text_at_stars_only(
        string pattern,
        string key,
        bool expected
    ) => await Assert.That(Pending.Matches(pattern, key)).IsEqualTo(expected);

    /// <summary>* より前が受け持ちの先頭の前の部分である型でのその全ての受け持ちで当たる key の失敗の要求</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task A_pattern_shared_by_several_scopes_is_reconciled_in_each_scope()
    {
        var ledger = new[] { new PendingItem("host:*:cell/x", "S3", "未実装") }.ToDictionary(item =>
            item.Key
        );

        var failingInFirst = Pending.Reconcile(
            "host:1:",
            Outcome(["host:1:cell/x", "host:1:cell/y"], ["host:1:cell/x"]),
            ledger
        );
        var passingInSecond = Pending.Reconcile("host:2:", Outcome(["host:2:cell/x"], []), ledger);
        var absentInThird = Pending.Reconcile("host:3:", Outcome(["host:3:cell/y"], []), ledger);
        var otherScope = Pending.Reconcile("other:", Outcome(["other:cell/x"], []), ledger);

        await Assert.That(failingInFirst).IsEmpty();
        await Assert
            .That(passingInSecond.Select(mismatch => mismatch.Split(": ")[0]))
            .IsEquivalentTo(["host:2:cell/x"]);
        await Assert
            .That(absentInThird.Select(mismatch => mismatch.Split(": ")[0]))
            .IsEquivalentTo(["host:*:cell/x"]);
        await Assert.That(otherScope).IsEmpty();
    }

    private static CheckOutcome Outcome(string[] evaluated, string[] failing) =>
        new(evaluated, failing.ToDictionary(key => key, _ => "失敗"));
}
