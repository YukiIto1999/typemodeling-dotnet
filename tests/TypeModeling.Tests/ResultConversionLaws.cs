using System.Globalization;
using CsCheck;
using TUnit.Core;
using TypeModeling.Domain;
using TypeModeling.Specification;

namespace TypeModeling.Tests;

/// <summary>Result の列への変換・平坦化・起きえない case を持つ Result からの取り出し・文字列表現の property 検証</summary>
public sealed class ResultConversionLaws
{
    private static Result<int, string> Continue(int value) =>
        value % 2 == 0 ? Result.Succeeded(value / 2) : Result.Failed("odd");

    /// <summary>ToEnumerable の成功のときの成功の値だけの列と失敗のときの空の列</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.ToEnumerable))]
    public void ToEnumerable_yields_only_the_success_value()
    {
        ResultSamples.Results.Sample(result =>
        {
            var expected = result.IsFailed(out _, out var value) ? Array.Empty<int>() : [value];
            return result.ToEnumerable().SequenceEqual(expected)
                && result.ToEnumerable().Count() == expected.Length
                && result.ToEnumerable().ToArray().SequenceEqual(expected);
        });
    }

    /// <summary>Flatten の成功の値の Result の返却
    /// 外側の失敗のそのままの返却
    /// Map の後の Flatten と Bind の一致</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Flatten))]
    public void Flatten_returns_the_inner_result_or_the_outer_failure()
    {
        ResultSamples
            .Results.Select(Gen.Bool)
            .Sample(
                (inner, outerSucceeded) =>
                {
                    Result<Result<int, string>, string> nested = outerSucceeded
                        ? Result.Succeeded(inner)
                        : Result.Failed("outer");
                    var expected = outerSucceeded ? inner : Result.Failed("outer");
                    return nested.Flatten() == expected
                        && inner.Map(Continue).Flatten() == inner.Bind(Continue);
                }
            );
    }

    /// <summary>IntoValue による失敗の型が Never の Result の成功の値の返却
    /// IntoFailure による成功の型が Never の Result の失敗の値の返却</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Infallible))]
    public void IntoValue_and_IntoFailure_return_the_only_possible_case()
    {
        Gen.Int.Sample(value =>
        {
            Result<int, Never> always = Result.Succeeded(value);
            Result<Never, int> never = Result.Failed(value);
            return always.IntoValue() == value && never.IntoFailure() == value;
        });
        _ = Expect.Throws<InvalidOperationException>(() =>
            new Result<int, Never>[1]
                .Single()
                .IntoValue()
        );
        _ = Expect.Throws<InvalidOperationException>(() =>
            new Result<Never, int>[1]
                .Single()
                .IntoFailure()
        );
    }

    /// <summary>持つ case の名前と値を示す文字列表現</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Formatting))]
    public void ToString_names_the_case_and_its_value()
    {
        Gen.Int[0, 1000]
            .Sample(value =>
            {
                var text = value.ToString(CultureInfo.InvariantCulture);
                Result<int, string> succeeded = Result.Succeeded(value);
                Result<int, string> failed = Result.Failed("x" + text);
                return succeeded.ToString() == "Succeeded { Value = " + text + " }"
                    && failed.ToString() == "Failed { Failure = x" + text + " }";
            });
    }
}
