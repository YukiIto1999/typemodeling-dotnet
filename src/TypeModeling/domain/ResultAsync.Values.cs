namespace TypeModeling.Domain;

/// <summary>非同期の Result からの値の取り出し</summary>
public static partial class ResultAsync
{
    /// <summary>成功なら成功の値を、失敗なら代わりの値を返す非同期の取り出し</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">値を取り出す Result を返す Task</param>
    /// <param name="fallback">失敗のときの値</param>
    /// <returns>成功の値か代わりの値</returns>
    public static async Task<TValue> ValueOrAsync<TValue, TFailure>(this Task<Result<TValue, TFailure>> result, TValue fallback) =>
        (await result.ConfigureAwait(false)).ValueOr(fallback);

    /// <summary>成功なら成功の値を、失敗なら代わりの値を返す非同期の取り出し</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">値を取り出す Result を返す Task</param>
    /// <param name="fallback">失敗の値から代わりの値を作る関数</param>
    /// <returns>成功の値か代わりの値</returns>
    public static async Task<TValue> ValueOrAsync<TValue, TFailure>(this Task<Result<TValue, TFailure>> result, Func<TFailure, TValue> fallback) =>
        (await result.ConfigureAwait(false)).ValueOr(fallback);

    /// <summary>成功なら成功の値を、失敗なら代わりの値を返す非同期の取り出し</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">値を取り出す Result を返す Task</param>
    /// <param name="fallback">失敗の値から代わりの値を作る Task を返す関数</param>
    /// <returns>成功の値か代わりの値</returns>
    public static async Task<TValue> ValueOrAsync<TValue, TFailure>(this Task<Result<TValue, TFailure>> result, Func<TFailure, Task<TValue>> fallback) =>
        await (await result.ConfigureAwait(false)).ValueOrAsync(fallback).ConfigureAwait(false);

    /// <summary>成功なら成功の値を、失敗なら代わりの値を返す非同期の取り出し</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">値を取り出す Result を返す Task</param>
    /// <param name="fallback">失敗の値から代わりの値を作る ValueTask を返す関数</param>
    /// <returns>成功の値か代わりの値</returns>
    public static async Task<TValue> ValueOrAsync<TValue, TFailure>(
        this Task<Result<TValue, TFailure>> result,
        Func<TFailure, ValueTask<TValue>> fallback) =>
        await (await result.ConfigureAwait(false)).ValueOrAsync(fallback).ConfigureAwait(false);

    /// <summary>成功なら成功の値を、失敗なら代わりの値を返す非同期の取り出し</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">値を取り出す Result を返す ValueTask</param>
    /// <param name="fallback">失敗のときの値</param>
    /// <returns>成功の値か代わりの値</returns>
    public static async ValueTask<TValue> ValueOrAsync<TValue, TFailure>(this ValueTask<Result<TValue, TFailure>> result, TValue fallback) =>
        (await result.ConfigureAwait(false)).ValueOr(fallback);

    /// <summary>成功なら成功の値を、失敗なら代わりの値を返す非同期の取り出し</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">値を取り出す Result を返す ValueTask</param>
    /// <param name="fallback">失敗の値から代わりの値を作る関数</param>
    /// <returns>成功の値か代わりの値</returns>
    public static async ValueTask<TValue> ValueOrAsync<TValue, TFailure>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TFailure, TValue> fallback) =>
        (await result.ConfigureAwait(false)).ValueOr(fallback);

    /// <summary>成功なら成功の値を、失敗なら代わりの値を返す非同期の取り出し</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">値を取り出す Result を返す ValueTask</param>
    /// <param name="fallback">失敗の値から代わりの値を作る Task を返す関数</param>
    /// <returns>成功の値か代わりの値</returns>
    public static async Task<TValue> ValueOrAsync<TValue, TFailure>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TFailure, Task<TValue>> fallback) =>
        await (await result.ConfigureAwait(false)).ValueOrAsync(fallback).ConfigureAwait(false);

    /// <summary>成功なら成功の値を、失敗なら代わりの値を返す非同期の取り出し</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">値を取り出す Result を返す ValueTask</param>
    /// <param name="fallback">失敗の値から代わりの値を作る ValueTask を返す関数</param>
    /// <returns>成功の値か代わりの値</returns>
    public static async ValueTask<TValue> ValueOrAsync<TValue, TFailure>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TFailure, ValueTask<TValue>> fallback) =>
        await (await result.ConfigureAwait(false)).ValueOrAsync(fallback).ConfigureAwait(false);

    /// <summary>成功なら成功の値を、失敗なら代わりの値を返す非同期の取り出し</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">値を取り出す Result</param>
    /// <param name="fallback">失敗の値から代わりの値を作る Task を返す関数</param>
    /// <returns>成功の値か代わりの値</returns>
    public static async Task<TValue> ValueOrAsync<TValue, TFailure>(this Result<TValue, TFailure> result, Func<TFailure, Task<TValue>> fallback) =>
        result.IsFailed(out var failed, out var value) ? await fallback(failed.Failure).ConfigureAwait(false) : value;

    /// <summary>成功なら成功の値を、失敗なら代わりの値を返す非同期の取り出し</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">値を取り出す Result</param>
    /// <param name="fallback">失敗の値から代わりの値を作る ValueTask を返す関数</param>
    /// <returns>成功の値か代わりの値</returns>
    public static async ValueTask<TValue> ValueOrAsync<TValue, TFailure>(
        this Result<TValue, TFailure> result,
        Func<TFailure, ValueTask<TValue>> fallback) =>
        result.IsFailed(out var failed, out var value) ? await fallback(failed.Failure).ConfigureAwait(false) : value;
}
