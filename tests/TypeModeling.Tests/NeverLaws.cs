using System.Reflection;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Domain;
using TypeModeling.Specification;

namespace TypeModeling.Tests;

/// <summary>無人の型が reflection からも構築できないことの確認</summary>
public sealed class NeverLaws
{
    /// <summary>非公開の constructor の呼び出しの、構築できない理由を付けた拒否</summary>
    /// <returns>構築の拒否の検証の完了</returns>
    [Test]
    [Verifies(typeof(UnitAndNeverCapabilities), nameof(UnitAndNeverCapabilities.Never))]
    public async Task Never_cannot_be_constructed_even_through_reflection()
    {
        var invocation = Expect.Throws<TargetInvocationException>(() =>
            Activator.CreateInstance(typeof(Never), nonPublic: true)!
        );

        await Assert.That(invocation.InnerException).IsTypeOf<InvalidOperationException>();
        await Assert.That(invocation.InnerException!.Message).IsEqualTo("Never は構築できない。");
    }
}
