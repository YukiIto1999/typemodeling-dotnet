using CsCheck;
using TUnit.Core;
using TypeModeling.Domain;
using TypeModeling.Specification;

namespace TypeModeling.Tests;

/// <summary>Result の連結・代わりの選択・取り出し・畳み込み・副作用・問いの property 検証</summary>
public sealed class ResultCombinatorLaws
{
    private static readonly Gen<(Result<int, string> Result, Result<int, string> Other)> Pairs =
        ResultSamples.Results.Select(ResultSamples.Results);

    /// <summary>And の成功のときの与えた Result と失敗のときのその失敗の返却</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Bind))]
    public void And_returns_the_next_result_only_after_a_success()
    {
        Pairs.Sample(
            (result, next) => result.And(next) == (result.IsFailed(out _, out _) ? result : next)
        );
    }

    /// <summary>Or と OrElse の成功の素通しと失敗のときの代わりの Result の返却
    /// 失敗の値での一度だけの関数の呼び出し</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.OrElse))]
    public void Or_and_OrElse_keep_a_success_and_replace_a_failure()
    {
        Pairs.Sample(
            (result, alternative) =>
            {
                var seen = new List<string>();
                var orElse = result.OrElse(failure =>
                {
                    seen.Add(failure);
                    return alternative;
                });
                var failed = result.IsFailed(out var failure, out _);
                var expected = failed ? alternative : result;
                return result.Or(alternative) == expected
                    && orElse == expected
                    && seen.SequenceEqual(failed ? [failure.Failure] : Array.Empty<string>());
            }
        );
    }

    /// <summary>OrElse による代わりの Result の失敗の型への移行</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.OrElse))]
    public void OrElse_changes_the_failure_type()
    {
        ResultSamples.Results.Sample(result =>
        {
            var lengths = result.OrElse<int, string, int>(failure => Result.Failed(failure.Length));
            Result<int, int> expected = result.IsFailed(out var failure, out var value)
                ? Result.Failed(failure.Failure.Length)
                : Result.Succeeded(value);
            return lengths == expected;
        });
    }

    /// <summary>ValueOr の成功のときの値と失敗のときの代わりの値の返却
    /// 失敗の値での一度だけの関数の呼び出し</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.ValueOr))]
    public void ValueOr_returns_the_value_or_the_fallback()
    {
        ResultSamples
            .Results.Select(Gen.Int)
            .Sample(
                (result, fallback) =>
                {
                    var seen = new List<string>();
                    var lazy = result.ValueOr(failure =>
                    {
                        seen.Add(failure);
                        return fallback;
                    });
                    var failed = result.IsFailed(out var failure, out var value);
                    var expected = failed ? fallback : value;
                    return result.ValueOr(fallback) == expected
                        && lazy == expected
                        && seen.SequenceEqual(failed ? [failure.Failure] : Array.Empty<string>());
                }
            );
    }

    /// <summary>Match の case ごとの関数の結果の返却
    /// fold の形の失敗のときの初期の状態の返却</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Match))]
    public void Match_folds_each_case()
    {
        ResultSamples
            .Results.Select(Gen.Int[-9, 9])
            .Sample(
                (result, state) =>
                {
                    var failed = result.IsFailed(out var failure, out var value);
                    return result.Match(item => state + item, state)
                            == (failed ? state : state + value)
                        && result.Match(item => -item, text => text.Length)
                            == (failed ? failure.Failure.Length : -value);
                }
            );
    }

    /// <summary>Tap の成功の値と TapFailure の失敗の値にだけの動作の適用と元の Result の返却</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Tap))]
    public void Tap_and_TapFailure_act_on_their_case_and_return_the_result()
    {
        ResultSamples.Results.Sample(result =>
        {
            var values = new List<int>();
            var failures = new List<string>();
            var tapped = result.Tap(values.Add).TapFailure(failures.Add);
            var failed = result.IsFailed(out var failure, out var value);
            return tapped == result
                && values.SequenceEqual(failed ? Array.Empty<int>() : [value])
                && failures.SequenceEqual(failed ? [failure.Failure] : Array.Empty<string>());
        });
    }

    /// <summary>Exists・ExistsFailure・ForAll・Contains の各 case の値についての問いへの答え</summary>
    [Test]
    [Verifies(typeof(ResultCapabilities), nameof(ResultCapabilities.Predicates))]
    public void Predicates_answer_questions_about_each_case()
    {
        ResultSamples
            .Results.Select(Gen.Int[-50, 50])
            .Sample(
                (result, probe) =>
                {
                    static bool Positive(int item) => item > 0;
                    static bool Long(string text) => text.Length > 2;
                    var failed = result.IsFailed(out var failure, out var value);
                    return result.Exists(Positive) == (!failed && Positive(value))
                        && result.ExistsFailure(Long) == (failed && Long(failure.Failure))
                        && result.ForAll(Positive) == (failed || Positive(value))
                        && result.Contains(probe) == (!failed && value == probe);
                }
            );
    }
}
