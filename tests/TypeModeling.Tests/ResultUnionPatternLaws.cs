using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Domain;
using TypeModeling.Specification;

namespace TypeModeling.Tests;

/// <summary>Result への pattern の検証
/// C# 15 の言語の union としての照合の確認は C# 15 で compile する net11.0 の build だけ</summary>
public sealed class ResultUnionPatternLaws
{
#if NET11_0_OR_GREATER
    /// <summary>
    /// C# 15 の null pattern の HasValue による未初期化の結果への一致
    /// case の pattern による未初期化の結果の観測としての送出
    /// </summary>
    /// <returns>確認の完了</returns>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.DefaultState))]
    public async Task The_null_pattern_reads_HasValue_and_case_patterns_observe_an_uninitialized_result()
    {
        var tested = new Result<int, string>[1].Single();
        await Assert.That(tested is null).IsTrue();
        await Assert.That(tested is not null).IsFalse();
        await Assert
            .That(
                tested switch
                {
                    null => "uninitialized",
                    Succeeded<int> => "succeeded",
                    Failed<string> => "failed",
                }
            )
            .IsEqualTo("uninitialized");

        var uninitialized = new Result<int, string>[1].Single();
        _ = Expect.Throws<InvalidOperationException>(() => uninitialized is Succeeded<int>);
        _ = Expect.Throws<InvalidOperationException>(() => uninitialized is Failed<string>);
        _ = Expect.Throws<InvalidOperationException>(() =>
            uninitialized switch
            {
                Succeeded<int> succeeded => succeeded.Value,
                Failed<string> failed => failed.Failure.Length,
            }
        );
        // 残りの arm を持つ照合での未初期化の結果の送出の観測
#pragma warning disable TYPMOD021
        _ = Expect.Throws<InvalidOperationException>(() =>
            uninitialized switch
            {
                Succeeded<int> succeeded => succeeded.Value,
                _ => 0,
            }
        );
        _ = Expect.Throws<InvalidOperationException>(() =>
        {
            switch (uninitialized)
            {
                case Succeeded<int> succeeded:
                    return succeeded.Value;
                default:
                    return 0;
            }
        });
#pragma warning restore TYPMOD021
    }
#endif

    /// <summary>case の型 pattern と object に入れた Result の不一致
    /// C# 15 での静的な型が Result の式だけの case の値への当たり</summary>
    /// <returns>確認の完了</returns>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Matching))]
    public async Task Case_patterns_do_not_match_a_result_boxed_as_object()
    {
        object[] boxed =
        [
            (Result<int, string>)Result.Succeeded(1),
            (Result<int, string>)Result.Failed("e"),
            new Result<int, string>[1].Single(),
        ];
        foreach (var value in boxed)
        {
            await Assert.That(value is Succeeded<int> or Failed<string>).IsFalse();
            await Assert.That(value is Result<int, string>).IsTrue();
        }

#if NET11_0_OR_GREATER
        await Assert
            .That(
                boxed[0] is Result<int, string> succeeded
                    && succeeded is Succeeded<int> { Value: 1 }
            )
            .IsTrue();
        await Assert
            .That(
                boxed[1] is Result<int, string> failed && failed is Failed<string> { Failure: "e" }
            )
            .IsTrue();
#endif
    }
}
