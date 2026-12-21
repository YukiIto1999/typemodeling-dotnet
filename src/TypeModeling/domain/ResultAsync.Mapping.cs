namespace TypeModeling.Domain;

/// <summary>Task と ValueTask の Result と、Task と ValueTask を返す関数に同期の組み合わせ子と同じ意味を与える combinator</summary>
public static partial class ResultAsync
{
    /// <summary>成功の値だけを写す非同期の変換</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">変換前の成功値の型</typeparam>
    /// <typeparam name="TResult">変換後の成功値の型</typeparam>
    /// <param name="result">変換の対象になる Result を返す Task</param>
    /// <param name="selector">成功値を変換する関数</param>
    /// <returns>成功なら変換した値の成功、失敗ならその失敗</returns>
    public static async Task<Result<TResult, TFailure>> MapAsync<TFailure, TValue, TResult>(
        this Task<Result<TValue, TFailure>> result,
        Func<TValue, TResult> selector) =>
        (await result.ConfigureAwait(false)).Map(selector);

    /// <summary>成功の値だけを写す非同期の変換</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">変換前の成功値の型</typeparam>
    /// <typeparam name="TResult">変換後の成功値の型</typeparam>
    /// <param name="result">変換の対象になる Result を返す Task</param>
    /// <param name="selector">成功値を変換する Task を返す関数</param>
    /// <returns>成功なら変換した値の成功、失敗ならその失敗</returns>
    public static async Task<Result<TResult, TFailure>> MapAsync<TFailure, TValue, TResult>(
        this Task<Result<TValue, TFailure>> result,
        Func<TValue, Task<TResult>> selector) =>
        await (await result.ConfigureAwait(false)).MapAsync(selector).ConfigureAwait(false);

    /// <summary>成功の値だけを写す非同期の変換</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">変換前の成功値の型</typeparam>
    /// <typeparam name="TResult">変換後の成功値の型</typeparam>
    /// <param name="result">変換の対象になる Result を返す Task</param>
    /// <param name="selector">成功値を変換する ValueTask を返す関数</param>
    /// <returns>成功なら変換した値の成功、失敗ならその失敗</returns>
    public static async Task<Result<TResult, TFailure>> MapAsync<TFailure, TValue, TResult>(
        this Task<Result<TValue, TFailure>> result,
        Func<TValue, ValueTask<TResult>> selector) =>
        await (await result.ConfigureAwait(false)).MapAsync(selector).ConfigureAwait(false);

    /// <summary>成功の値だけを写す非同期の変換</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">変換前の成功値の型</typeparam>
    /// <typeparam name="TResult">変換後の成功値の型</typeparam>
    /// <param name="result">変換の対象になる Result を返す ValueTask</param>
    /// <param name="selector">成功値を変換する関数</param>
    /// <returns>成功なら変換した値の成功、失敗ならその失敗</returns>
    public static async ValueTask<Result<TResult, TFailure>> MapAsync<TFailure, TValue, TResult>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TValue, TResult> selector) =>
        (await result.ConfigureAwait(false)).Map(selector);

    /// <summary>成功の値だけを写す非同期の変換</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">変換前の成功値の型</typeparam>
    /// <typeparam name="TResult">変換後の成功値の型</typeparam>
    /// <param name="result">変換の対象になる Result を返す ValueTask</param>
    /// <param name="selector">成功値を変換する Task を返す関数</param>
    /// <returns>成功なら変換した値の成功、失敗ならその失敗</returns>
    public static async Task<Result<TResult, TFailure>> MapAsync<TFailure, TValue, TResult>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TValue, Task<TResult>> selector) =>
        await (await result.ConfigureAwait(false)).MapAsync(selector).ConfigureAwait(false);

    /// <summary>成功の値だけを写す非同期の変換</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">変換前の成功値の型</typeparam>
    /// <typeparam name="TResult">変換後の成功値の型</typeparam>
    /// <param name="result">変換の対象になる Result を返す ValueTask</param>
    /// <param name="selector">成功値を変換する ValueTask を返す関数</param>
    /// <returns>成功なら変換した値の成功、失敗ならその失敗</returns>
    public static async ValueTask<Result<TResult, TFailure>> MapAsync<TFailure, TValue, TResult>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TValue, ValueTask<TResult>> selector) =>
        await (await result.ConfigureAwait(false)).MapAsync(selector).ConfigureAwait(false);

    /// <summary>成功の値だけを写す非同期の変換</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">変換前の成功値の型</typeparam>
    /// <typeparam name="TResult">変換後の成功値の型</typeparam>
    /// <param name="result">変換の対象になる Result</param>
    /// <param name="selector">成功値を変換する Task を返す関数</param>
    /// <returns>成功なら変換した値の成功、失敗ならその失敗</returns>
    public static async Task<Result<TResult, TFailure>> MapAsync<TFailure, TValue, TResult>(
        this Result<TValue, TFailure> result,
        Func<TValue, Task<TResult>> selector) =>
        result.IsFailed(out var failed, out var value) ? failed : Result.Succeeded(await selector(value).ConfigureAwait(false));

    /// <summary>成功の値だけを写す非同期の変換</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">変換前の成功値の型</typeparam>
    /// <typeparam name="TResult">変換後の成功値の型</typeparam>
    /// <param name="result">変換の対象になる Result</param>
    /// <param name="selector">成功値を変換する ValueTask を返す関数</param>
    /// <returns>成功なら変換した値の成功、失敗ならその失敗</returns>
    public static async ValueTask<Result<TResult, TFailure>> MapAsync<TFailure, TValue, TResult>(
        this Result<TValue, TFailure> result,
        Func<TValue, ValueTask<TResult>> selector) =>
        result.IsFailed(out var failed, out var value) ? failed : Result.Succeeded(await selector(value).ConfigureAwait(false));

    /// <summary>成功のときだけ次の Result へ進む非同期の連結</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">前段の成功値の型</typeparam>
    /// <typeparam name="TResult">次の Result の成功値の型</typeparam>
    /// <param name="result">前段になる Result を返す Task</param>
    /// <param name="binder">成功値から次の Result を作る関数</param>
    /// <returns>成功なら次の Result、失敗なら次を評価しないその失敗</returns>
    public static async Task<Result<TResult, TFailure>> BindAsync<TFailure, TValue, TResult>(
        this Task<Result<TValue, TFailure>> result,
        Func<TValue, Result<TResult, TFailure>> binder) =>
        (await result.ConfigureAwait(false)).Bind(binder);

    /// <summary>成功のときだけ次の Result へ進む非同期の連結</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">前段の成功値の型</typeparam>
    /// <typeparam name="TResult">次の Result の成功値の型</typeparam>
    /// <param name="result">前段になる Result を返す Task</param>
    /// <param name="binder">成功値から次の Result を作る Task を返す関数</param>
    /// <returns>成功なら次の Result、失敗なら次を評価しないその失敗</returns>
    public static async Task<Result<TResult, TFailure>> BindAsync<TFailure, TValue, TResult>(
        this Task<Result<TValue, TFailure>> result,
        Func<TValue, Task<Result<TResult, TFailure>>> binder) =>
        await (await result.ConfigureAwait(false)).BindAsync(binder).ConfigureAwait(false);

    /// <summary>成功のときだけ次の Result へ進む非同期の連結</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">前段の成功値の型</typeparam>
    /// <typeparam name="TResult">次の Result の成功値の型</typeparam>
    /// <param name="result">前段になる Result を返す Task</param>
    /// <param name="binder">成功値から次の Result を作る ValueTask を返す関数</param>
    /// <returns>成功なら次の Result、失敗なら次を評価しないその失敗</returns>
    public static async Task<Result<TResult, TFailure>> BindAsync<TFailure, TValue, TResult>(
        this Task<Result<TValue, TFailure>> result,
        Func<TValue, ValueTask<Result<TResult, TFailure>>> binder) =>
        await (await result.ConfigureAwait(false)).BindAsync(binder).ConfigureAwait(false);

    /// <summary>成功のときだけ次の Result へ進む非同期の連結</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">前段の成功値の型</typeparam>
    /// <typeparam name="TResult">次の Result の成功値の型</typeparam>
    /// <param name="result">前段になる Result を返す ValueTask</param>
    /// <param name="binder">成功値から次の Result を作る関数</param>
    /// <returns>成功なら次の Result、失敗なら次を評価しないその失敗</returns>
    public static async ValueTask<Result<TResult, TFailure>> BindAsync<TFailure, TValue, TResult>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TValue, Result<TResult, TFailure>> binder) =>
        (await result.ConfigureAwait(false)).Bind(binder);

    /// <summary>成功のときだけ次の Result へ進む非同期の連結</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">前段の成功値の型</typeparam>
    /// <typeparam name="TResult">次の Result の成功値の型</typeparam>
    /// <param name="result">前段になる Result を返す ValueTask</param>
    /// <param name="binder">成功値から次の Result を作る Task を返す関数</param>
    /// <returns>成功なら次の Result、失敗なら次を評価しないその失敗</returns>
    public static async Task<Result<TResult, TFailure>> BindAsync<TFailure, TValue, TResult>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TValue, Task<Result<TResult, TFailure>>> binder) =>
        await (await result.ConfigureAwait(false)).BindAsync(binder).ConfigureAwait(false);

    /// <summary>成功のときだけ次の Result へ進む非同期の連結</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">前段の成功値の型</typeparam>
    /// <typeparam name="TResult">次の Result の成功値の型</typeparam>
    /// <param name="result">前段になる Result を返す ValueTask</param>
    /// <param name="binder">成功値から次の Result を作る ValueTask を返す関数</param>
    /// <returns>成功なら次の Result、失敗なら次を評価しないその失敗</returns>
    public static async ValueTask<Result<TResult, TFailure>> BindAsync<TFailure, TValue, TResult>(
        this ValueTask<Result<TValue, TFailure>> result,
        Func<TValue, ValueTask<Result<TResult, TFailure>>> binder) =>
        await (await result.ConfigureAwait(false)).BindAsync(binder).ConfigureAwait(false);

    /// <summary>成功のときだけ次の Result へ進む非同期の連結</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">前段の成功値の型</typeparam>
    /// <typeparam name="TResult">次の Result の成功値の型</typeparam>
    /// <param name="result">前段になる Result</param>
    /// <param name="binder">成功値から次の Result を作る Task を返す関数</param>
    /// <returns>成功なら次の Result、失敗なら次を評価しないその失敗</returns>
    public static async Task<Result<TResult, TFailure>> BindAsync<TFailure, TValue, TResult>(
        this Result<TValue, TFailure> result,
        Func<TValue, Task<Result<TResult, TFailure>>> binder) =>
        result.IsFailed(out var failed, out var value) ? failed : await binder(value).ConfigureAwait(false);

    /// <summary>成功のときだけ次の Result へ進む非同期の連結</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="TValue">前段の成功値の型</typeparam>
    /// <typeparam name="TResult">次の Result の成功値の型</typeparam>
    /// <param name="result">前段になる Result</param>
    /// <param name="binder">成功値から次の Result を作る ValueTask を返す関数</param>
    /// <returns>成功なら次の Result、失敗なら次を評価しないその失敗</returns>
    public static async ValueTask<Result<TResult, TFailure>> BindAsync<TFailure, TValue, TResult>(
        this Result<TValue, TFailure> result,
        Func<TValue, ValueTask<Result<TResult, TFailure>>> binder) =>
        result.IsFailed(out var failed, out var value) ? failed : await binder(value).ConfigureAwait(false);
}
