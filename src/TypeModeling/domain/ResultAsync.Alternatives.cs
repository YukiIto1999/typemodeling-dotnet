namespace TypeModeling.Domain;

/// <summary>非同期の Result の代わりの選択</summary>
public static partial class ResultAsync
{
    /// <summary>失敗のときだけ失敗の値から作る Result へ移る非同期の選択</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">元の失敗を表す型</typeparam>
    /// <typeparam name="TFailureNext">代わりの Result の失敗を表す型</typeparam>
    /// <param name="result">最初に見る Result を返す Task</param>
    /// <param name="alternative">失敗の値から代わりの Result を作る関数</param>
    /// <returns>成功ならその成功、失敗なら関数で作った Result</returns>
    public static async Task<Result<TValue, TFailureNext>> OrElseAsync<TValue, TFailure, TFailureNext>(
        this Task<Result<TValue, TFailure>> result,
        Func<TFailure, Result<TValue, TFailureNext>> alternative) =>
        (await result.ConfigureAwait(false)).OrElse(alternative);

    /// <summary>失敗のときだけ失敗の値から作る Result へ移る非同期の選択</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">元の失敗を表す型</typeparam>
    /// <typeparam name="TFailureNext">代わりの Result の失敗を表す型</typeparam>
    /// <param name="result">最初に見る Result を返す Task</param>
    /// <param name="alternative">失敗の値から代わりの Result を作る Task を返す関数</param>
    /// <returns>成功ならその成功、失敗なら関数で作った Result</returns>
    public static async Task<Result<TValue, TFailureNext>> OrElseAsync<TValue, TFailure, TFailureNext>(
        this Task<Result<TValue, TFailure>> result,
        Func<TFailure, Task<Result<TValue, TFailureNext>>> alternative) =>
        await (await result.ConfigureAwait(false)).OrElseAsync(alternative).ConfigureAwait(false);

    /// <summary>失敗のときだけ失敗の値から作る Result へ移る非同期の選択</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">元の失敗を表す型</typeparam>
    /// <typeparam name="TFailureNext">代わりの Result の失敗を表す型</typeparam>
    /// <param name="result">最初に見る Result を返す Task</param>
    /// <param name="alternative">失敗の値から代わりの Result を作る ValueTask を返す関数</param>
    /// <returns>成功ならその成功、失敗なら関数で作った Result</returns>
    public static async Task<Result<TValue, TFailureNext>> OrElseAsync<TValue, TFailure, TFailureNext>(
        this Task<Result<TValue, TFailure>> result,
        Func<TFailure, ValueTask<Result<TValue, TFailureNext>>> alternative) =>
        await (await result.ConfigureAwait(false)).OrElseAsync(alternative).ConfigureAwait(false);

    /// <summary>失敗のときだけ失敗の値から作る Result へ移る非同期の選択</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">元の失敗を表す型</typeparam>
    /// <typeparam name="TFailureNext">代わりの Result の失敗を表す型</typeparam>
    /// <param name="result">最初に見る Result を返す ValueTask</param>
    /// <param name="alternative">失敗の値から代わりの Result を作る関数</param>
    /// <returns>成功ならその成功、失敗なら関数で作った Result</returns>
    public static async ValueTask<Result<TValue, TFailureNext>> OrElseAsync<TValue, TFailure, TFailureNext>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TFailure, Result<TValue, TFailureNext>> alternative) =>
        (await result.ConfigureAwait(false)).OrElse(alternative);

    /// <summary>失敗のときだけ失敗の値から作る Result へ移る非同期の選択</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">元の失敗を表す型</typeparam>
    /// <typeparam name="TFailureNext">代わりの Result の失敗を表す型</typeparam>
    /// <param name="result">最初に見る Result を返す ValueTask</param>
    /// <param name="alternative">失敗の値から代わりの Result を作る Task を返す関数</param>
    /// <returns>成功ならその成功、失敗なら関数で作った Result</returns>
    public static async Task<Result<TValue, TFailureNext>> OrElseAsync<TValue, TFailure, TFailureNext>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TFailure, Task<Result<TValue, TFailureNext>>> alternative) =>
        await (await result.ConfigureAwait(false)).OrElseAsync(alternative).ConfigureAwait(false);

    /// <summary>失敗のときだけ失敗の値から作る Result へ移る非同期の選択</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">元の失敗を表す型</typeparam>
    /// <typeparam name="TFailureNext">代わりの Result の失敗を表す型</typeparam>
    /// <param name="result">最初に見る Result を返す ValueTask</param>
    /// <param name="alternative">失敗の値から代わりの Result を作る ValueTask を返す関数</param>
    /// <returns>成功ならその成功、失敗なら関数で作った Result</returns>
    public static async ValueTask<Result<TValue, TFailureNext>> OrElseAsync<TValue, TFailure, TFailureNext>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TFailure, ValueTask<Result<TValue, TFailureNext>>> alternative) =>
        await (await result.ConfigureAwait(false)).OrElseAsync(alternative).ConfigureAwait(false);

    /// <summary>失敗のときだけ失敗の値から作る Result へ移る非同期の選択</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">元の失敗を表す型</typeparam>
    /// <typeparam name="TFailureNext">代わりの Result の失敗を表す型</typeparam>
    /// <param name="result">最初に見る Result</param>
    /// <param name="alternative">失敗の値から代わりの Result を作る Task を返す関数</param>
    /// <returns>成功ならその成功、失敗なら関数で作った Result</returns>
    public static async Task<Result<TValue, TFailureNext>> OrElseAsync<TValue, TFailure, TFailureNext>(
        this Result<TValue, TFailure> result,
        Func<TFailure, Task<Result<TValue, TFailureNext>>> alternative) =>
        result.IsFailed(out var failed, out var value)
            ? await alternative(failed.Failure).ConfigureAwait(false)
            : Result.Succeeded(value);

    /// <summary>失敗のときだけ失敗の値から作る Result へ移る非同期の選択</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">元の失敗を表す型</typeparam>
    /// <typeparam name="TFailureNext">代わりの Result の失敗を表す型</typeparam>
    /// <param name="result">最初に見る Result</param>
    /// <param name="alternative">失敗の値から代わりの Result を作る ValueTask を返す関数</param>
    /// <returns>成功ならその成功、失敗なら関数で作った Result</returns>
    public static async ValueTask<Result<TValue, TFailureNext>> OrElseAsync<TValue, TFailure, TFailureNext>(
        this Result<TValue, TFailure> result,
        Func<TFailure, ValueTask<Result<TValue, TFailureNext>>> alternative) =>
        result.IsFailed(out var failed, out var value)
            ? await alternative(failed.Failure).ConfigureAwait(false)
            : Result.Succeeded(value);
}
