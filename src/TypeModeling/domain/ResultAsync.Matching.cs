namespace TypeModeling.Domain;

/// <summary>非同期の Result の畳み込み</summary>
public static partial class ResultAsync
{
    /// <summary>成功の値への関数か、失敗の値への関数による非同期の畳み込み</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TResult">畳み込んだ値の型</typeparam>
    /// <param name="result">畳み込む Result を返す Task</param>
    /// <param name="onSucceeded">成功の値から変換する関数</param>
    /// <param name="onFailed">失敗の値から変換する関数</param>
    /// <returns>どちらかの関数の結果</returns>
    public static async Task<TResult> MatchAsync<TValue, TFailure, TResult>(
        this Task<Result<TValue, TFailure>> result,
        Func<TValue, TResult> onSucceeded,
        Func<TFailure, TResult> onFailed) =>
        (await result.ConfigureAwait(false)).Match(onSucceeded, onFailed);

    /// <summary>成功の値への関数か、失敗の値への関数による非同期の畳み込み</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TResult">畳み込んだ値の型</typeparam>
    /// <param name="result">畳み込む Result を返す Task</param>
    /// <param name="onSucceeded">成功の値から変換する Task を返す関数</param>
    /// <param name="onFailed">失敗の値から変換する Task を返す関数</param>
    /// <returns>どちらかの関数の結果</returns>
    public static async Task<TResult> MatchAsync<TValue, TFailure, TResult>(
        this Task<Result<TValue, TFailure>> result,
        Func<TValue, Task<TResult>> onSucceeded,
        Func<TFailure, Task<TResult>> onFailed) =>
        await (await result.ConfigureAwait(false)).MatchAsync(onSucceeded, onFailed).ConfigureAwait(false);

    /// <summary>成功の値への関数か、失敗の値への関数による非同期の畳み込み</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TResult">畳み込んだ値の型</typeparam>
    /// <param name="result">畳み込む Result を返す Task</param>
    /// <param name="onSucceeded">成功の値から変換する ValueTask を返す関数</param>
    /// <param name="onFailed">失敗の値から変換する ValueTask を返す関数</param>
    /// <returns>どちらかの関数の結果</returns>
    public static async Task<TResult> MatchAsync<TValue, TFailure, TResult>(
        this Task<Result<TValue, TFailure>> result,
        Func<TValue, ValueTask<TResult>> onSucceeded,
        Func<TFailure, ValueTask<TResult>> onFailed) =>
        await (await result.ConfigureAwait(false)).MatchAsync(onSucceeded, onFailed).ConfigureAwait(false);

    /// <summary>成功の値への関数か、失敗の値への関数による非同期の畳み込み</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TResult">畳み込んだ値の型</typeparam>
    /// <param name="result">畳み込む Result を返す ValueTask</param>
    /// <param name="onSucceeded">成功の値から変換する関数</param>
    /// <param name="onFailed">失敗の値から変換する関数</param>
    /// <returns>どちらかの関数の結果</returns>
    public static async ValueTask<TResult> MatchAsync<TValue, TFailure, TResult>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TValue, TResult> onSucceeded,
        Func<TFailure, TResult> onFailed) =>
        (await result.ConfigureAwait(false)).Match(onSucceeded, onFailed);

    /// <summary>成功の値への関数か、失敗の値への関数による非同期の畳み込み</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TResult">畳み込んだ値の型</typeparam>
    /// <param name="result">畳み込む Result を返す ValueTask</param>
    /// <param name="onSucceeded">成功の値から変換する Task を返す関数</param>
    /// <param name="onFailed">失敗の値から変換する Task を返す関数</param>
    /// <returns>どちらかの関数の結果</returns>
    public static async Task<TResult> MatchAsync<TValue, TFailure, TResult>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TValue, Task<TResult>> onSucceeded,
        Func<TFailure, Task<TResult>> onFailed) =>
        await (await result.ConfigureAwait(false)).MatchAsync(onSucceeded, onFailed).ConfigureAwait(false);

    /// <summary>成功の値への関数か、失敗の値への関数による非同期の畳み込み</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TResult">畳み込んだ値の型</typeparam>
    /// <param name="result">畳み込む Result を返す ValueTask</param>
    /// <param name="onSucceeded">成功の値から変換する ValueTask を返す関数</param>
    /// <param name="onFailed">失敗の値から変換する ValueTask を返す関数</param>
    /// <returns>どちらかの関数の結果</returns>
    public static async ValueTask<TResult> MatchAsync<TValue, TFailure, TResult>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TValue, ValueTask<TResult>> onSucceeded,
        Func<TFailure, ValueTask<TResult>> onFailed) =>
        await (await result.ConfigureAwait(false)).MatchAsync(onSucceeded, onFailed).ConfigureAwait(false);

    /// <summary>成功の値への関数か、失敗の値への関数による非同期の畳み込み</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TResult">畳み込んだ値の型</typeparam>
    /// <param name="result">畳み込む Result</param>
    /// <param name="onSucceeded">成功の値から変換する Task を返す関数</param>
    /// <param name="onFailed">失敗の値から変換する Task を返す関数</param>
    /// <returns>どちらかの関数の結果</returns>
    public static async Task<TResult> MatchAsync<TValue, TFailure, TResult>(
        this Result<TValue, TFailure> result,
        Func<TValue, Task<TResult>> onSucceeded,
        Func<TFailure, Task<TResult>> onFailed) =>
        result.IsFailed(out var failed, out var value)
            ? await onFailed(failed.Failure).ConfigureAwait(false)
            : await onSucceeded(value).ConfigureAwait(false);

    /// <summary>成功の値への関数か、失敗の値への関数による非同期の畳み込み</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TResult">畳み込んだ値の型</typeparam>
    /// <param name="result">畳み込む Result</param>
    /// <param name="onSucceeded">成功の値から変換する ValueTask を返す関数</param>
    /// <param name="onFailed">失敗の値から変換する ValueTask を返す関数</param>
    /// <returns>どちらかの関数の結果</returns>
    public static async ValueTask<TResult> MatchAsync<TValue, TFailure, TResult>(
        this Result<TValue, TFailure> result,
        Func<TValue, ValueTask<TResult>> onSucceeded,
        Func<TFailure, ValueTask<TResult>> onFailed) =>
        result.IsFailed(out var failed, out var value)
            ? await onFailed(failed.Failure).ConfigureAwait(false)
            : await onSucceeded(value).ConfigureAwait(false);
}
