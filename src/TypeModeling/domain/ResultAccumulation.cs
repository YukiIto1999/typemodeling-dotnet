namespace TypeModeling.Domain;

/// <summary>全ての想定内の失敗を集める combinator</summary>
/// <remarks>
/// F# の Validation に当たる型
/// 最初の失敗で止めない全ての失敗の返却
/// </remarks>
public static partial class ResultAccumulation
{
    /// <summary>全ての失敗を集める結果の並びの束ね</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="results">束ねる結果の並び</param>
    /// <returns>
    /// 全て成功なら成功値の並び
    /// それ以外は全ての失敗
    /// </returns>
    public static Result<IReadOnlyList<TValue>, NonEmptyList<TFailure>> Accumulate<
        TValue,
        TFailure
    >(this IEnumerable<Result<TValue, TFailure>> results) =>
        results.Accumulate(static result => result);

    /// <summary>要素ごとの変換の結果の全ての失敗を集める束ね</summary>
    /// <typeparam name="TSource">要素の型</typeparam>
    /// <typeparam name="TResult">変換の成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="source">変換する要素の並び</param>
    /// <param name="selector">要素ごとの変換</param>
    /// <returns>
    /// 全て成功なら成功値の並び
    /// それ以外は全ての失敗
    /// </returns>
    public static Result<IReadOnlyList<TResult>, NonEmptyList<TFailure>> Accumulate<
        TSource,
        TResult,
        TFailure
    >(this IEnumerable<TSource> source, Func<TSource, Result<TResult, TFailure>> selector)
    {
        var values = new List<TResult>();
        List<TFailure>? failures = null;
        foreach (var item in source)
        {
            var value = Take(selector(item), ref failures);
            if (failures is null)
                values.Add(value!);
        }

        return failures is null
            ? Result.Succeeded<IReadOnlyList<TResult>>(values.AsReadOnly())
            : Collected<IReadOnlyList<TResult>, TFailure>(failures);
    }

    /// <summary>二つの結果の成功値の組合せと両方の失敗の収集</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TFirst">一つ目の成功値の型</typeparam>
    /// <typeparam name="TSecond">二つ目の成功値の型</typeparam>
    /// <typeparam name="TResult">組み合わせた値の型</typeparam>
    /// <param name="first">一つ目の結果</param>
    /// <param name="second">二つ目の結果</param>
    /// <param name="combine">両方の成功値の組合せ</param>
    /// <returns>
    /// 両方成功なら組み合わせた値
    /// それ以外は起きた全ての失敗
    /// </returns>
    public static Result<TResult, NonEmptyList<TFailure>> Zip<TFailure, TFirst, TSecond, TResult>(
        this Result<TFirst, TFailure> first,
        Result<TSecond, TFailure> second,
        Func<TFirst, TSecond, TResult> combine
    )
    {
        var firstFailed = first.IsFailed(out var firstFailure, out var firstValue);
        var secondFailed = second.IsFailed(out var secondFailure, out var secondValue);
        return (firstFailed, secondFailed) switch
        {
            (false, false) => Result.Succeeded(combine(firstValue!, secondValue!)),
            (true, false) => Result.Failed(NonEmptyList.Create(firstFailure.Failure)),
            (false, true) => Result.Failed(NonEmptyList.Create(secondFailure.Failure)),
            (true, true) => Result.Failed(
                NonEmptyList.Create(firstFailure.Failure, secondFailure.Failure)
            ),
        };
    }

    /// <summary>成功値の取り出しと失敗の列への追加</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">取り出す結果</param>
    /// <param name="failures">
    /// 起きた失敗の列
    /// 作る時点は最初の失敗
    /// </param>
    /// <returns>
    /// 成功値
    /// 失敗なら既定値
    /// </returns>
    private static TValue? Take<TValue, TFailure>(
        Result<TValue, TFailure> result,
        ref List<TFailure>? failures
    )
    {
        if (!result.IsFailed(out var failed, out var value))
            return value;

        (failures ??= []).Add(failed.Failure);
        return default;
    }

    /// <summary>起きた順の全ての失敗の結果</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="failures">一つ以上の失敗</param>
    /// <returns>失敗を並べた空でない列の失敗</returns>
    private static Result<TValue, NonEmptyList<TFailure>> Collected<TValue, TFailure>(
        List<TFailure> failures
    ) => Result.Failed(NonEmptyList.FromSequence(failures)!);
}
