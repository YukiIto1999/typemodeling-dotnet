using System.Reflection;
using System.Runtime.CompilerServices;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Domain;
using TypeModeling.Specification;

namespace TypeModeling.Tests;

/// <summary>無人の型が reflection からも構築できないことの確認</summary>
public sealed class NeverLaws
{
    /// <summary>非公開の constructor の呼び出しの構築できない理由を付けた拒否</summary>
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

    /// <summary>Absurd による Never の失敗の側の任意の型への合わせ
    /// 構築を経ない値で呼んだときの例外</summary>
    /// <returns>変換の検証の完了</returns>
    [Test]
    [Verifies(typeof(UnitAndNeverCapabilities), nameof(UnitAndNeverCapabilities.Absurd))]
    public async Task Absurd_fits_the_impossible_case_to_any_type()
    {
        Result<int, Never> always = Result.Succeeded(3);
        Result<Never, string> never = Result.Failed("e");
        await Assert
            .That(always.Match(value => value, failure => failure.Absurd<int>()))
            .IsEqualTo(3);
        await Assert
            .That(never.Match(value => value.Absurd<string>(), failure => failure))
            .IsEqualTo("e");

        if (RuntimeHelpers.GetUninitializedObject(typeof(Never)) is not Never forged)
            throw new InvalidOperationException("構築を経ない Never の値を作れなかった。");

        var absurd = Expect.Throws<InvalidOperationException>(() => forged.Absurd<object>());
        await Assert.That(absurd.Message).IsEqualTo("Never の値は存在しない。");
    }
}
