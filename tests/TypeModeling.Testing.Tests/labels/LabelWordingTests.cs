using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Testing.Labels;

namespace TypeModeling.Testing.Tests.Labels;

/// <summary>コメントの一行のラベルの判定の検証</summary>
public sealed class LabelWordingTests
{
    /// <summary>句読点と接続詞と文末による違反の種類の報告</summary>
    /// <param name="line">コメントの記号を外した一行</param>
    /// <param name="issues">違反の種類を並べた文字列</param>
    /// <returns>判定の検証の完了</returns>
    [Test]
    [Arguments("値を返す。", "punctuation, predicate ending")]
    [Arguments("値の写し、元の値", "punctuation")]
    [Arguments("値の写し,元の値", "punctuation")]
    [Arguments("入力の検証 出力の整形", "space for punctuation")]
    [Arguments("入力の検証\u3000出力の整形", "space for punctuation")]
    [Arguments("入力および出力の検証", "bundling")]
    [Arguments("入力または出力の検証", "bundling")]
    [Arguments("値の写しです", "polite ending")]
    [Arguments("値を返します", "polite ending")]
    [Arguments("値を返す", "predicate ending")]
    [Arguments("値を読み込んだ", "predicate ending")]
    [Arguments("値が正しい", "predicate ending")]
    [Arguments("値が無い", "predicate ending")]
    [Arguments("値が高い", "predicate ending")]
    [Arguments("値を変えず", "predicate ending")]
    [Arguments("値を返すべき", "predicate ending")]
    [Arguments("値を返す:", "predicate ending")]
    [Arguments("- 値を返す", "predicate ending")]
    [Arguments("値を返す(既定)", "predicate ending")]
    [Arguments("値を返す(既定(互換))", "predicate ending")]
    [Arguments("(全体が括弧書きでも値を返す)", "predicate ending")]
    [Arguments("前の行の括弧を閉じて値を返す)", "predicate ending")]
    public async Task A_line_that_is_not_a_noun_label_is_reported(string line, string issues) =>
        await Assert.That(string.Join(", ", LabelWording.IssuesOf(line))).IsEqualTo(issues);

    /// <summary>体言止めのラベルと判定の対象でない行の受理</summary>
    /// <param name="line">コメントの記号を外した一行</param>
    /// <returns>判定の検証の完了</returns>
    [Test]
    [Arguments("値の写し")]
    [Arguments("値と型の組")]
    [Arguments("値の違い")]
    [Arguments("値の写しのはず")]
    [Arguments("一件ずつの照合")]
    [Arguments("member の外に及び得る編集")]
    [Arguments("他の行におよびうる変更")]
    [Arguments("要素は二つ")]
    [Arguments("要素は 2 つ")]
    [Arguments("(値の写し)")]
    [Arguments("Returns the copied value, or null.")]
    [Arguments("詳細は https://example.com/a,b.html の表")]
    [Arguments("`a, b` の組")]
    [Arguments("「値。」の禁止")]
    [Arguments("属性・.Value の取得")]
    [Arguments("\"a b\" の引用")]
    [Arguments("| 列 | 値。 |")]
    [Arguments("# 見出し。")]
    [Arguments("── 見出し ──")]
    [Arguments("")]
    public async Task A_noun_label_and_a_line_outside_the_rules_are_accepted(string line) =>
        await Assert.That(LabelWording.IssuesOf(line)).IsEmpty();
}
