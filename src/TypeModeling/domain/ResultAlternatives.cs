namespace TypeModeling.Domain;

/// <summary>失敗のときに別の結果へ移る combinator</summary>
public static class ResultAlternatives
{
    /// <summary>
    /// 選択
    /// 失敗なら与えた結果
    /// 成功ならその成功
    /// </summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">元の失敗を表す型</typeparam>
    /// <typeparam name="TFailureNext">代わりの結果の失敗を表す型</typeparam>
    /// <param name="result">元の結果</param>
    /// <param name="alternative">元の結果が失敗のときの結果</param>
    /// <returns>
    /// 成功なら元の成功
    /// 失敗なら <paramref name="alternative"/>
    /// </returns>
    public static Result<TValue, TFailureNext> Or<TValue, TFailure, TFailureNext>(
        this Result<TValue, TFailure> result,
        Result<TValue, TFailureNext> alternative
    ) => result.IsFailed(out _, out var value) ? alternative : Result.Succeeded(value);

    /// <summary>
    /// 選択
    /// 失敗なら失敗の値から作る別の結果
    /// 成功ならその成功
    /// </summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">元の失敗を表す型</typeparam>
    /// <typeparam name="TFailureNext">代わりの結果の失敗を表す型</typeparam>
    /// <param name="result">元の結果</param>
    /// <param name="alternative">
    /// 失敗の値から代わりの結果を作る関数
    /// 成功なら呼ばない関数
    /// </param>
    /// <returns>
    /// 成功なら元の成功
    /// 失敗なら <paramref name="alternative"/> の結果
    /// </returns>
    public static Result<TValue, TFailureNext> OrElse<TValue, TFailure, TFailureNext>(
        this Result<TValue, TFailure> result,
        Func<TFailure, Result<TValue, TFailureNext>> alternative
    ) =>
        result.IsFailed(out var failed, out var value)
            ? alternative(failed.Failure)
            : Result.Succeeded(value);
}
