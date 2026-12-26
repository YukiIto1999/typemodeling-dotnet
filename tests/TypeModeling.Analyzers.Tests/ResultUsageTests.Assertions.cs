using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Analyzers.Tests;

/// <summary>確かめた対象を返すアサーションでの捨てた値の規則の適用範囲</summary>
public sealed partial class ResultUsageTests
{
    // 同期で対象を返すアサーションの同名の型の合成
    // 理由: analyzer の名前空間での判定
    private const string AssertionLibraries = """
        namespace Xunit
        {
            public class Fixture { }

            public static class Assert
            {
                public static T IsType<T>(object value) => (T)value;
                public static T Single<T>(System.Collections.Generic.IEnumerable<T> values) => default!;
                [TypeModeling.Domain.MustUse]
                public static T Pick<T>(System.Collections.Generic.IEnumerable<T> values) => default!;
            }
        }

        namespace Microsoft.VisualStudio.TestTools.UnitTesting
        {
            public static class Assert
            {
                public static T IsInstanceOfType<T>(object value) => (T)value;
            }
        }

        namespace Shouldly
        {
            public static class ShouldBeTestExtensions
            {
                public static T ShouldBeOfType<T>(this object value) => (T)value;
            }
        }
        """;

    /// <summary>await で対象を返す TUnit のアサーションの報告の無さ
    /// 同じ対象を作った非同期の呼び出しの報告</summary>
    [Test]
    public async Task Awaiting_an_assertion_on_a_must_use_value_is_not_reported()
    {
        var messages = await Messages(
            """
            using System.Collections.Generic;
            using System.Threading.Tasks;
            using Probe;
            using TUnit.Assertions;
            using TUnit.Assertions.Core;
            using TUnit.Assertions.Extensions;
            using TypeModeling.Domain;

            internal sealed class SucceededAssertion(AssertionContext<Result<int, string>> context)
                : Assertion<Result<int, string>>(context)
            {
                protected override string GetExpectation() => "to succeed";
            }

            internal static class Assertions
            {
                internal static SucceededAssertion Succeeds(this IAssertionSource<Result<int, string>> source) =>
                    new(source.Context);
            }

            internal static class Use
            {
                private static Result<int, string> Make() => Source.Parse("x");
                private static Task<Result<int, string>> MakeAsync() => Task.FromResult(Make());

                internal static async Task Check(Result<int, string> result, List<Result<int, string>> results, object boxed)
                {
                    await Assert.That(result).IsEqualTo(Make());
                    await Assert.That(result).IsNotEqualTo(Make()).And.IsEqualTo(result).Because("same");
                    await Assert.That(Make).IsEqualTo(result);
                    await Assert.That(MakeAsync).IsEqualTo(result);
                    await Assert.That(boxed).IsTypeOf<Result<int, string>>();
                    await Assert.That(results).HasSingleItem();
                    await Assert.That(result).Succeeds();
                    await MakeAsync();
                }
            }
            """
        );

        await Assert
            .That(messages)
            .IsEquivalentTo([
                "'MakeAsync' の値は使う必要がある。理由: 失敗を見落とす。捨てる場合は discard に代入して明示する。",
            ]);
    }

    /// <summary>同期で対象を返すアサーションの報告の無さ
    /// 同じ形で結果を作る呼び出しの報告
    /// MustUse を付けたアサーションの method の報告
    /// ライブラリの型から派生した class の自前の method の報告</summary>
    [Test]
    public async Task Discarding_the_subject_of_an_assertion_is_not_reported()
    {
        var messages = await Messages(
            """
            using System.Collections.Generic;
            using Shouldly;
            using TypeModeling.Domain;

            internal static class Bus
            {
                internal static T Send<T>(object message) => (T)message;
            }

            internal sealed class Use : Xunit.Fixture
            {
                private static Result<int, string> Make() => Probe.Source.Parse("x");

                internal static void Check(object boxed, List<Result<int, string>> results)
                {
                    Xunit.Assert.IsType<Result<int, string>>(boxed);
                    Xunit.Assert.Single(results);
                    Microsoft.VisualStudio.TestTools.UnitTesting.Assert.IsInstanceOfType<Result<int, string>>(boxed);
                    boxed.ShouldBeOfType<Result<int, string>>();
                    Xunit.Assert.Pick(results);
                    Bus.Send<Result<int, string>>(boxed);
                    Make();
                }
            }

            """ + AssertionLibraries
        );

        await Assert
            .That(messages)
            .IsEquivalentTo([
                "'Pick' の値は使う必要がある。捨てる場合は discard に代入して明示する。",
                "'Send' の値は使う必要がある。理由: 失敗を見落とす。捨てる場合は discard に代入して明示する。",
                "'Make' の値は使う必要がある。理由: 失敗を見落とす。捨てる場合は discard に代入して明示する。",
            ]);
    }
}
