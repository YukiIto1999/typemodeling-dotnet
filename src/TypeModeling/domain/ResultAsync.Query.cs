namespace TypeModeling.Domain;

/// <summary>非同期の Result の query 式</summary>
public static partial class ResultAsync
{
    /// <summary>query 式の select に当たる、非同期の Result の成功値の変換</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">変換前の成功値の型</typeparam>
    /// <typeparam name="TResult">変換後の成功値の型</typeparam>
    /// <param name="result">変換の対象になる Result を返す Task</param>
    /// <param name="selector">成功値を変換する関数</param>
    /// <returns>成功なら変換した値の成功、失敗ならその失敗</returns>
    public static async Task<Result<TResult, TFailure>> Select<TFailure, TValue, TResult>(
        this Task<Result<TValue, TFailure>> result,
        Func<TValue, TResult> selector) =>
        (await result.ConfigureAwait(false)).Map(selector);

    /// <summary>query 式の select に当たる、非同期の Result の成功値の変換</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">変換前の成功値の型</typeparam>
    /// <typeparam name="TResult">変換後の成功値の型</typeparam>
    /// <param name="result">変換の対象になる Result を返す ValueTask</param>
    /// <param name="selector">成功値を変換する関数</param>
    /// <returns>成功なら変換した値の成功、失敗ならその失敗</returns>
    public static async ValueTask<Result<TResult, TFailure>> Select<TFailure, TValue, TResult>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TValue, TResult> selector) =>
        (await result.ConfigureAwait(false)).Map(selector);

    /// <summary>query 式の二つ目以降の from に当たる非同期の連結</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">前段の成功値の型</typeparam>
    /// <typeparam name="TIntermediate">次段の成功値の型</typeparam>
    /// <typeparam name="TResult">両方の成功値から作る値の型</typeparam>
    /// <param name="result">前段になる Result を返す Task</param>
    /// <param name="binder">成功値から次の Result を作る関数</param>
    /// <param name="project">両方の成功値から結果の値を作る関数</param>
    /// <returns>両方が成功した場合だけ成功</returns>
    public static async Task<Result<TResult, TFailure>> SelectMany<TFailure, TValue, TIntermediate, TResult>(
        this Task<Result<TValue, TFailure>> result,
        Func<TValue, Result<TIntermediate, TFailure>> binder,
        Func<TValue, TIntermediate, TResult> project) =>
        (await result.ConfigureAwait(false)).SelectMany(binder, project);

    /// <summary>query 式の二つ目以降の from に当たる非同期の連結</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">前段の成功値の型</typeparam>
    /// <typeparam name="TIntermediate">次段の成功値の型</typeparam>
    /// <typeparam name="TResult">両方の成功値から作る値の型</typeparam>
    /// <param name="result">前段になる Result を返す Task</param>
    /// <param name="binder">成功値から次の Result を作る Task を返す関数</param>
    /// <param name="project">両方の成功値から結果の値を作る関数</param>
    /// <returns>両方が成功した場合だけ成功</returns>
    public static async Task<Result<TResult, TFailure>> SelectMany<TFailure, TValue, TIntermediate, TResult>(
        this Task<Result<TValue, TFailure>> result,
        Func<TValue, Task<Result<TIntermediate, TFailure>>> binder,
        Func<TValue, TIntermediate, TResult> project) =>
        await (await result.ConfigureAwait(false)).SelectMany(binder, project).ConfigureAwait(false);

    /// <summary>query 式の二つ目以降の from に当たる非同期の連結</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">前段の成功値の型</typeparam>
    /// <typeparam name="TIntermediate">次段の成功値の型</typeparam>
    /// <typeparam name="TResult">両方の成功値から作る値の型</typeparam>
    /// <param name="result">前段になる Result を返す Task</param>
    /// <param name="binder">成功値から次の Result を作る ValueTask を返す関数</param>
    /// <param name="project">両方の成功値から結果の値を作る関数</param>
    /// <returns>両方が成功した場合だけ成功</returns>
    public static async Task<Result<TResult, TFailure>> SelectMany<TFailure, TValue, TIntermediate, TResult>(
        this Task<Result<TValue, TFailure>> result,
        Func<TValue, ValueTask<Result<TIntermediate, TFailure>>> binder,
        Func<TValue, TIntermediate, TResult> project) =>
        await (await result.ConfigureAwait(false)).SelectMany(binder, project).ConfigureAwait(false);

    /// <summary>query 式の二つ目以降の from に当たる非同期の連結</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">前段の成功値の型</typeparam>
    /// <typeparam name="TIntermediate">次段の成功値の型</typeparam>
    /// <typeparam name="TResult">両方の成功値から作る値の型</typeparam>
    /// <param name="result">前段になる Result を返す ValueTask</param>
    /// <param name="binder">成功値から次の Result を作る関数</param>
    /// <param name="project">両方の成功値から結果の値を作る関数</param>
    /// <returns>両方が成功した場合だけ成功</returns>
    public static async ValueTask<Result<TResult, TFailure>> SelectMany<TFailure, TValue, TIntermediate, TResult>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TValue, Result<TIntermediate, TFailure>> binder,
        Func<TValue, TIntermediate, TResult> project) =>
        (await result.ConfigureAwait(false)).SelectMany(binder, project);

    /// <summary>query 式の二つ目以降の from に当たる非同期の連結</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">前段の成功値の型</typeparam>
    /// <typeparam name="TIntermediate">次段の成功値の型</typeparam>
    /// <typeparam name="TResult">両方の成功値から作る値の型</typeparam>
    /// <param name="result">前段になる Result を返す ValueTask</param>
    /// <param name="binder">成功値から次の Result を作る Task を返す関数</param>
    /// <param name="project">両方の成功値から結果の値を作る関数</param>
    /// <returns>両方が成功した場合だけ成功</returns>
    public static async Task<Result<TResult, TFailure>> SelectMany<TFailure, TValue, TIntermediate, TResult>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TValue, Task<Result<TIntermediate, TFailure>>> binder,
        Func<TValue, TIntermediate, TResult> project) =>
        await (await result.ConfigureAwait(false)).SelectMany(binder, project).ConfigureAwait(false);

    /// <summary>query 式の二つ目以降の from に当たる非同期の連結</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">前段の成功値の型</typeparam>
    /// <typeparam name="TIntermediate">次段の成功値の型</typeparam>
    /// <typeparam name="TResult">両方の成功値から作る値の型</typeparam>
    /// <param name="result">前段になる Result を返す ValueTask</param>
    /// <param name="binder">成功値から次の Result を作る ValueTask を返す関数</param>
    /// <param name="project">両方の成功値から結果の値を作る関数</param>
    /// <returns>両方が成功した場合だけ成功</returns>
    public static async ValueTask<Result<TResult, TFailure>> SelectMany<TFailure, TValue, TIntermediate, TResult>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TValue, ValueTask<Result<TIntermediate, TFailure>>> binder,
        Func<TValue, TIntermediate, TResult> project) =>
        await (await result.ConfigureAwait(false)).SelectMany(binder, project).ConfigureAwait(false);

    /// <summary>query 式の二つ目以降の from に当たる非同期の連結</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">前段の成功値の型</typeparam>
    /// <typeparam name="TIntermediate">次段の成功値の型</typeparam>
    /// <typeparam name="TResult">両方の成功値から作る値の型</typeparam>
    /// <param name="result">前段になる Result</param>
    /// <param name="binder">成功値から次の Result を作る Task を返す関数</param>
    /// <param name="project">両方の成功値から結果の値を作る関数</param>
    /// <returns>両方が成功した場合だけ成功</returns>
    public static async Task<Result<TResult, TFailure>> SelectMany<TFailure, TValue, TIntermediate, TResult>(
        this Result<TValue, TFailure> result,
        Func<TValue, Task<Result<TIntermediate, TFailure>>> binder,
        Func<TValue, TIntermediate, TResult> project)
    {
        if (result.IsFailed(out var failed, out var value))
            return failed;

        var next = await binder(value).ConfigureAwait(false);
        return next.Map(intermediate => project(value, intermediate));
    }

    /// <summary>query 式の二つ目以降の from に当たる非同期の連結</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">前段の成功値の型</typeparam>
    /// <typeparam name="TIntermediate">次段の成功値の型</typeparam>
    /// <typeparam name="TResult">両方の成功値から作る値の型</typeparam>
    /// <param name="result">前段になる Result</param>
    /// <param name="binder">成功値から次の Result を作る ValueTask を返す関数</param>
    /// <param name="project">両方の成功値から結果の値を作る関数</param>
    /// <returns>両方が成功した場合だけ成功</returns>
    public static async ValueTask<Result<TResult, TFailure>> SelectMany<TFailure, TValue, TIntermediate, TResult>(
        this Result<TValue, TFailure> result,
        Func<TValue, ValueTask<Result<TIntermediate, TFailure>>> binder,
        Func<TValue, TIntermediate, TResult> project)
    {
        if (result.IsFailed(out var failed, out var value))
            return failed;

        var next = await binder(value).ConfigureAwait(false);
        return next.Map(intermediate => project(value, intermediate));
    }
}
