namespace TypeModeling.Domain;

/// <summary>非同期の Result の失敗の写像</summary>
public static partial class ResultAsync
{
    /// <summary>想定内の失敗だけを写す非同期の変換</summary>
    /// <typeparam name="TFailure">写像前の失敗の型</typeparam>
    /// <typeparam name="TFailureMapped">写像後の失敗の型</typeparam>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <param name="result">写像の対象になる Result を返す Task</param>
    /// <param name="selector">失敗の値を変換する関数</param>
    /// <returns>失敗なら写した失敗、成功ならその成功</returns>
    public static async Task<Result<TValue, TFailureMapped>> MapFailureAsync<TFailure, TFailureMapped, TValue>(
        this Task<Result<TValue, TFailure>> result,
        Func<TFailure, TFailureMapped> selector) =>
        (await result.ConfigureAwait(false)).MapFailure(selector);

    /// <summary>想定内の失敗だけを写す非同期の変換</summary>
    /// <typeparam name="TFailure">写像前の失敗の型</typeparam>
    /// <typeparam name="TFailureMapped">写像後の失敗の型</typeparam>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <param name="result">写像の対象になる Result を返す Task</param>
    /// <param name="selector">失敗の値を変換する Task を返す関数</param>
    /// <returns>失敗なら写した失敗、成功ならその成功</returns>
    public static async Task<Result<TValue, TFailureMapped>> MapFailureAsync<TFailure, TFailureMapped, TValue>(
        this Task<Result<TValue, TFailure>> result,
        Func<TFailure, Task<TFailureMapped>> selector) =>
        await (await result.ConfigureAwait(false)).MapFailureAsync(selector).ConfigureAwait(false);

    /// <summary>想定内の失敗だけを写す非同期の変換</summary>
    /// <typeparam name="TFailure">写像前の失敗の型</typeparam>
    /// <typeparam name="TFailureMapped">写像後の失敗の型</typeparam>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <param name="result">写像の対象になる Result を返す Task</param>
    /// <param name="selector">失敗の値を変換する ValueTask を返す関数</param>
    /// <returns>失敗なら写した失敗、成功ならその成功</returns>
    public static async Task<Result<TValue, TFailureMapped>> MapFailureAsync<TFailure, TFailureMapped, TValue>(
        this Task<Result<TValue, TFailure>> result,
        Func<TFailure, ValueTask<TFailureMapped>> selector) =>
        await (await result.ConfigureAwait(false)).MapFailureAsync(selector).ConfigureAwait(false);

    /// <summary>想定内の失敗だけを写す非同期の変換</summary>
    /// <typeparam name="TFailure">写像前の失敗の型</typeparam>
    /// <typeparam name="TFailureMapped">写像後の失敗の型</typeparam>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <param name="result">写像の対象になる Result を返す ValueTask</param>
    /// <param name="selector">失敗の値を変換する関数</param>
    /// <returns>失敗なら写した失敗、成功ならその成功</returns>
    public static async ValueTask<Result<TValue, TFailureMapped>> MapFailureAsync<TFailure, TFailureMapped, TValue>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TFailure, TFailureMapped> selector) =>
        (await result.ConfigureAwait(false)).MapFailure(selector);

    /// <summary>想定内の失敗だけを写す非同期の変換</summary>
    /// <typeparam name="TFailure">写像前の失敗の型</typeparam>
    /// <typeparam name="TFailureMapped">写像後の失敗の型</typeparam>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <param name="result">写像の対象になる Result を返す ValueTask</param>
    /// <param name="selector">失敗の値を変換する Task を返す関数</param>
    /// <returns>失敗なら写した失敗、成功ならその成功</returns>
    public static async Task<Result<TValue, TFailureMapped>> MapFailureAsync<TFailure, TFailureMapped, TValue>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TFailure, Task<TFailureMapped>> selector) =>
        await (await result.ConfigureAwait(false)).MapFailureAsync(selector).ConfigureAwait(false);

    /// <summary>想定内の失敗だけを写す非同期の変換</summary>
    /// <typeparam name="TFailure">写像前の失敗の型</typeparam>
    /// <typeparam name="TFailureMapped">写像後の失敗の型</typeparam>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <param name="result">写像の対象になる Result を返す ValueTask</param>
    /// <param name="selector">失敗の値を変換する ValueTask を返す関数</param>
    /// <returns>失敗なら写した失敗、成功ならその成功</returns>
    public static async ValueTask<Result<TValue, TFailureMapped>> MapFailureAsync<TFailure, TFailureMapped, TValue>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TFailure, ValueTask<TFailureMapped>> selector) =>
        await (await result.ConfigureAwait(false)).MapFailureAsync(selector).ConfigureAwait(false);

    /// <summary>想定内の失敗だけを写す非同期の変換</summary>
    /// <typeparam name="TFailure">写像前の失敗の型</typeparam>
    /// <typeparam name="TFailureMapped">写像後の失敗の型</typeparam>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <param name="result">写像の対象になる Result</param>
    /// <param name="selector">失敗の値を変換する Task を返す関数</param>
    /// <returns>失敗なら写した失敗、成功ならその成功</returns>
    public static async Task<Result<TValue, TFailureMapped>> MapFailureAsync<TFailure, TFailureMapped, TValue>(
        this Result<TValue, TFailure> result,
        Func<TFailure, Task<TFailureMapped>> selector) =>
        result.IsFailed(out var failed, out var value)
            ? Result.Failed(await selector(failed.Failure).ConfigureAwait(false))
            : Result.Succeeded(value);

    /// <summary>想定内の失敗だけを写す非同期の変換</summary>
    /// <typeparam name="TFailure">写像前の失敗の型</typeparam>
    /// <typeparam name="TFailureMapped">写像後の失敗の型</typeparam>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <param name="result">写像の対象になる Result</param>
    /// <param name="selector">失敗の値を変換する ValueTask を返す関数</param>
    /// <returns>失敗なら写した失敗、成功ならその成功</returns>
    public static async ValueTask<Result<TValue, TFailureMapped>> MapFailureAsync<TFailure, TFailureMapped, TValue>(
        this Result<TValue, TFailure> result,
        Func<TFailure, ValueTask<TFailureMapped>> selector) =>
        result.IsFailed(out var failed, out var value)
            ? Result.Failed(await selector(failed.Failure).ConfigureAwait(false))
            : Result.Succeeded(value);
}
