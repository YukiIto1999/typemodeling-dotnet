namespace TypeModeling.Domain;

/// <summary>結果を変えずに副作用を挟む combinator</summary>
public static class ResultSideEffects
{
    /// <summary>成功の値にだけ動作を当てて元の結果を返す副作用の差し込み</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">元の結果</param>
    /// <param name="action">成功の値に当てる動作</param>
    /// <returns>元の結果</returns>
    public static Result<TValue, TFailure> Tap<TValue, TFailure>(
        this Result<TValue, TFailure> result,
        Action<TValue> action
    )
    {
        if (!result.IsFailed(out _, out var value))
            action(value);

        return result;
    }

    /// <summary>失敗の値にだけ動作を当てて元の結果を返す副作用の差し込み</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">元の結果</param>
    /// <param name="action">失敗の値に当てる動作</param>
    /// <returns>元の結果</returns>
    public static Result<TValue, TFailure> TapFailure<TValue, TFailure>(
        this Result<TValue, TFailure> result,
        Action<TFailure> action
    )
    {
        if (result.IsFailed(out var failed, out _))
            action(failed.Failure);

        return result;
    }
}
