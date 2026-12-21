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

    /// <summary>台帳の key と型に当たる key が全て失敗し、台帳に無い key が通るなら、食い違いは無い</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Failures_listed_in_the_ledger_and_other_passes_agree() =>
        await Assert
            .That(
                Pending.Reconcile(
                    "a:",
                    Outcome(
                        ["a:failing", "a:passing", "a:gone", "a:cell/x@ns2.0", "a:cell/y@ns2.0", "a:cell/x@net10", "a:fine"],
                        ["a:failing", "a:passing", "a:gone", "a:cell/x@ns2.0", "a:cell/y@ns2.0"]
                    ),
                    Ledger
                )
            )
            .IsEmpty();

    /// <summary>
    /// 台帳に無い失敗、台帳にあるのに通った key、型に当たるのに通った key、台帳にあるのに評価しなかった key を全て報告し、
    /// 他の受け持ちの key は見ない
    /// </summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Unlisted_failures_listed_passes_and_unevaluated_keys_are_reported()
    {
        var mismatches = Pending.Reconcile(
            "a:",
            Outcome(["a:failing", "a:passing", "a:new", "a:cell/x@ns2.0", "a:cell/y@ns2.0"], ["a:failing", "a:new", "a:cell/x@ns2.0"]),
            Ledger
        );

        await Assert.That(mismatches.Select(mismatch => mismatch.Split(": ")[0])).IsEquivalentTo(["a:cell/y@ns2.0", "a:gone", "a:new", "a:passing"]);
    }

    /// <summary>型の * は空を含む任意の文字列に当たり、型の他の部分は文字どおりに当たる</summary>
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
    public async Task Patterns_match_any_text_at_stars_only(string pattern, string key, bool expected) =>
        await Assert.That(Pending.Matches(pattern, key)).IsEqualTo(expected);

    private static CheckOutcome Outcome(string[] evaluated, string[] failing) => new(evaluated, failing.ToDictionary(key => key, _ => "失敗"));
}
