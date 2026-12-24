using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;

namespace TypeModeling.Specification.Tests;

/// <summary>完全性の規則が破った仕様を破った規則で報告し破らない仕様を通すことの確認</summary>
public sealed class CompletenessRuleTests
{
    /// <summary>規則ごとの破り方</summary>
    /// <returns>破り方</returns>
    public static IEnumerable<Func<Breach>> AllBreaches() =>
        Breaches.All.Select(breach => (Func<Breach>)(() => breach));

    /// <summary>規則を一つも破らない仕様でのどの規則の報告も無いこと</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task A_complete_specification_has_no_violations() =>
        await Assert.That(CompletenessRules.Check(Sample.Model)).IsEmpty();

    /// <summary>破った仕様での破った規則の全ての報告と他の規則の報告の無いこと</summary>
    /// <param name="breach">破り方</param>
    /// <returns>確認の完了</returns>
    [Test]
    [MethodDataSource(nameof(AllBreaches))]
    public async Task A_breach_is_reported_by_exactly_the_rules_it_breaks(Breach breach)
    {
        var reported = CompletenessRules
            .Check(breach.Model)
            .Select(violation => violation.Rule)
            .Distinct()
            .Order();

        await Assert.That(reported).IsEquivalentTo(breach.Rules.Order());
    }

    /// <summary>どの規則にもあるそれだけを確かめる破り方</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Every_rule_has_a_breach()
    {
        var breached = Breaches.All.SelectMany(breach => breach.Rules).ToHashSet();
        var rules = CompletenessRules.All.Select(rule => rule.Method.Name);

        await Assert.That(rules.Where(rule => !breached.Contains(rule))).IsEmpty();
    }

    /// <summary>この repository の仕様がどの規則も破らないこと</summary>
    /// <remarks>失敗の出力に違反を全て並べるための一つの文字列での比較</remarks>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task The_current_specification_has_no_violations() =>
        await Assert
            .That(
                string.Join(
                    "\n",
                    CompletenessRules
                        .Check(Catalog.Current)
                        .Select(violation =>
                            $"{violation.Rule} {violation.Subject}: {violation.Detail}"
                        )
                )
            )
            .IsEmpty();
}
