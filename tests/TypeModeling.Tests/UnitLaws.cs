using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Domain;
using TypeModeling.Specification;

namespace TypeModeling.Tests;

/// <summary>値を持たない成功の型がただ一つの値として常に等価であることの確認</summary>
public sealed class UnitLaws
{
    /// <summary>任意の Unit 値同士の等価性</summary>
    [Test]
    [Verifies(typeof(UnitAndNeverCapabilities), nameof(UnitAndNeverCapabilities.Unit))]
    public async Task Any_two_unit_values_are_always_equal()
    {
        var first = Unit.Value;
        var second = Unit.Value;

        await Assert.That(first == second).IsTrue();
        await Assert.That(first != second).IsFalse();
        await Assert.That(first.Equals(second)).IsTrue();
    }

    /// <summary>唯一値の空の組としての文字列表現</summary>
    /// <returns>文字列表現の検証の完了</returns>
    [Test]
    public async Task The_unit_value_is_shown_as_an_empty_tuple() =>
        await Assert.That(Unit.Value.ToString()).IsEqualTo("()");
}
