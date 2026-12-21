namespace TypeModeling.Domain;

/// <summary>非同期の Result に副作用を挟む combinator</summary>
public static partial class ResultAsync
{
    /// <summary>成功の値にだけ非同期の動作を当て、元の Result を返す</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">元の Result を返す Task</param>
    /// <param name="action">成功の値に当てる動作</param>
    /// <returns>元の Result</returns>
    public static async Task<Result<TValue, TFailure>> TapAsync<TValue, TFailure>(this Task<Result<TValue, TFailure>> result, Action<TValue> action) =>
        (await result.ConfigureAwait(false)).Tap(action);

    /// <summary>成功の値にだけ非同期の動作を当て、元の Result を返す</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">元の Result を返す Task</param>
    /// <param name="action">成功の値に当てる Task を返す動作</param>
    /// <returns>元の Result</returns>
    public static async Task<Result<TValue, TFailure>> TapAsync<TValue, TFailure>(
        this Task<Result<TValue, TFailure>> result,
        Func<TValue, Task> action) =>
        await (await result.ConfigureAwait(false)).TapAsync(action).ConfigureAwait(false);

    /// <summary>成功の値にだけ非同期の動作を当て、元の Result を返す</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">元の Result を返す Task</param>
    /// <param name="action">成功の値に当てる ValueTask を返す動作</param>
    /// <returns>元の Result</returns>
    public static async Task<Result<TValue, TFailure>> TapAsync<TValue, TFailure>(
        this Task<Result<TValue, TFailure>> result,
        Func<TValue, ValueTask> action) =>
        await (await result.ConfigureAwait(false)).TapAsync(action).ConfigureAwait(false);

    /// <summary>成功の値にだけ非同期の動作を当て、元の Result を返す</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">元の Result を返す ValueTask</param>
    /// <param name="action">成功の値に当てる動作</param>
    /// <returns>元の Result</returns>
    public static async ValueTask<Result<TValue, TFailure>> TapAsync<TValue, TFailure>(
        this ValueTask<Result<TValue, TFailure>> result,
        Action<TValue> action) =>
        (await result.ConfigureAwait(false)).Tap(action);

    /// <summary>成功の値にだけ非同期の動作を当て、元の Result を返す</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">元の Result を返す ValueTask</param>
    /// <param name="action">成功の値に当てる Task を返す動作</param>
    /// <returns>元の Result</returns>
    public static async Task<Result<TValue, TFailure>> TapAsync<TValue, TFailure>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TValue, Task> action) =>
        await (await result.ConfigureAwait(false)).TapAsync(action).ConfigureAwait(false);

    /// <summary>成功の値にだけ非同期の動作を当て、元の Result を返す</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">元の Result を返す ValueTask</param>
    /// <param name="action">成功の値に当てる ValueTask を返す動作</param>
    /// <returns>元の Result</returns>
    public static async ValueTask<Result<TValue, TFailure>> TapAsync<TValue, TFailure>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TValue, ValueTask> action) =>
        await (await result.ConfigureAwait(false)).TapAsync(action).ConfigureAwait(false);

    /// <summary>成功の値にだけ非同期の動作を当て、元の Result を返す</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">元の Result</param>
    /// <param name="action">成功の値に当てる Task を返す動作</param>
    /// <returns>元の Result</returns>
    public static async Task<Result<TValue, TFailure>> TapAsync<TValue, TFailure>(this Result<TValue, TFailure> result, Func<TValue, Task> action)
    {
        if (!result.IsFailed(out _, out var value))
            await action(value).ConfigureAwait(false);

        return result;
    }

    /// <summary>成功の値にだけ非同期の動作を当て、元の Result を返す</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">元の Result</param>
    /// <param name="action">成功の値に当てる ValueTask を返す動作</param>
    /// <returns>元の Result</returns>
    public static async ValueTask<Result<TValue, TFailure>> TapAsync<TValue, TFailure>(
        this Result<TValue, TFailure> result,
        Func<TValue, ValueTask> action)
    {
        if (!result.IsFailed(out _, out var value))
            await action(value).ConfigureAwait(false);

        return result;
    }
}
