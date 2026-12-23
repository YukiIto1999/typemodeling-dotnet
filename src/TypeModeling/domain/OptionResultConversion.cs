namespace TypeModeling.Domain;

/// <summary>Option と Result の相互の変換と入れ替え</summary>
public static class OptionResultConversion
{
    /// <summary>Some を成功に None を与えた失敗に写す変換</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <typeparam name="TFailure">None のときの失敗の型</typeparam>
    /// <param name="option">変換する Option</param>
    /// <param name="failure">None のときの失敗</param>
    /// <returns>Some の値の成功か与えた失敗</returns>
    public static Result<T, TFailure> ToResult<T, TFailure>(
        this Option<T> option,
        TFailure failure
    ) => option.IsNone(out var value) ? Result.Failed(failure) : Result.Succeeded(value);

    /// <summary>Some を成功に None を関数で作る失敗に写す変換</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <typeparam name="TFailure">None のときの失敗の型</typeparam>
    /// <param name="option">変換する Option</param>
    /// <param name="failure">None のときの失敗を作る関数</param>
    /// <returns>Some の値の成功か関数で作った失敗</returns>
    public static Result<T, TFailure> ToResult<T, TFailure>(
        this Option<T> option,
        Func<TFailure> failure
    ) => option.IsNone(out var value) ? Result.Failed(failure()) : Result.Succeeded(value);

    /// <summary>成功の値を Some に失敗を None に写す変換</summary>
    /// <typeparam name="TValue">成功の値の型</typeparam>
    /// <typeparam name="TFailure">失敗の型</typeparam>
    /// <param name="result">変換する Result</param>
    /// <returns>成功の値の Some か None</returns>
    /// <exception cref="InvalidOperationException">未初期化の Result</exception>
    public static Option<TValue> ToOption<TValue, TFailure>(this Result<TValue, TFailure> result) =>
        result.IsFailed(out _, out var value) ? Option.None : Option.Some(value);

    /// <summary>失敗の値を Some に成功を None に写す変換</summary>
    /// <typeparam name="TValue">成功の値の型</typeparam>
    /// <typeparam name="TFailure">失敗の型</typeparam>
    /// <param name="result">変換する Result</param>
    /// <returns>失敗の値の Some か None</returns>
    /// <exception cref="InvalidOperationException">未初期化の Result</exception>
    public static Option<TFailure> ToFailureOption<TValue, TFailure>(
        this Result<TValue, TFailure> result
    ) => result.IsFailed(out var failed, out _) ? Option.Some(failed.Failure) : Option.None;

    /// <summary>Result を値に持つ Option の Option を成功の値に持つ Result への入れ替え</summary>
    /// <typeparam name="T">成功の値の型</typeparam>
    /// <typeparam name="TFailure">失敗の型</typeparam>
    /// <param name="option">入れ替える Option</param>
    /// <returns>
    /// None は Succeeded(None)
    /// Some(Succeeded(x)) は Succeeded(Some(x))
    /// Some(Failed(e)) は Failed(e)
    /// </returns>
    public static Result<Option<T>, TFailure> Transpose<T, TFailure>(
        this Option<Result<T, TFailure>> option
    )
    {
        if (option.IsNone(out var result))
            return Result.Succeeded<Option<T>>(Option.None);

        return result.IsFailed(out var failed, out var value)
            ? failed
            : Result.Succeeded<Option<T>>(Option.Some(value));
    }

    /// <summary>Option を成功の値に持つ Result の Result を値に持つ Option への入れ替え</summary>
    /// <typeparam name="TValue">Some の値の型</typeparam>
    /// <typeparam name="TFailure">失敗の型</typeparam>
    /// <param name="result">入れ替える Result</param>
    /// <returns>
    /// Succeeded(None) は None
    /// Succeeded(Some(x)) は Some(Succeeded(x))
    /// Failed(e) は Some(Failed(e))
    /// </returns>
    /// <exception cref="InvalidOperationException">未初期化の Result</exception>
    public static Option<Result<TValue, TFailure>> Transpose<TValue, TFailure>(
        this Result<Option<TValue>, TFailure> result
    )
    {
        if (result.IsFailed(out var failed, out var option))
            return Option.Some<Result<TValue, TFailure>>(failed);

        return option.IsNone(out var value)
            ? Option.None
            : Option.Some<Result<TValue, TFailure>>(Result.Succeeded(value));
    }
}
