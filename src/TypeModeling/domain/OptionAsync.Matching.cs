namespace TypeModeling.Domain;

/// <summary>非同期の Option の畳み込み</summary>
public static partial class OptionAsync
{
    /// <summary>Some の値への関数か、None のときの関数による非同期の畳み込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <typeparam name="TResult">畳み込んだ値の型</typeparam>
    /// <param name="option">畳み込む Option を返す Task</param>
    /// <param name="onSome">Some の値からの変換</param>
    /// <param name="onNone">None のときの値を作る関数</param>
    /// <returns>どちらかの関数の結果</returns>
    public static async Task<TResult> MatchAsync<T, TResult>(this Task<Option<T>> option, Func<T, TResult> onSome, Func<TResult> onNone) =>
        (await option.ConfigureAwait(false)).Match(onSome, onNone);

    /// <summary>Some の値への関数か、None のときの関数による非同期の畳み込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <typeparam name="TResult">畳み込んだ値の型</typeparam>
    /// <param name="option">畳み込む Option を返す Task</param>
    /// <param name="onSome">Some の値から Task で変換する関数</param>
    /// <param name="onNone">None のときの値を作る Task を返す関数</param>
    /// <returns>どちらかの関数の結果</returns>
    public static async Task<TResult> MatchAsync<T, TResult>(this Task<Option<T>> option, Func<T, Task<TResult>> onSome, Func<Task<TResult>> onNone) =>
        await (await option.ConfigureAwait(false)).MatchAsync(onSome, onNone).ConfigureAwait(false);

    /// <summary>Some の値への関数か、None のときの関数による非同期の畳み込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <typeparam name="TResult">畳み込んだ値の型</typeparam>
    /// <param name="option">畳み込む Option を返す Task</param>
    /// <param name="onSome">Some の値から ValueTask で変換する関数</param>
    /// <param name="onNone">None のときの値を作る ValueTask を返す関数</param>
    /// <returns>どちらかの関数の結果</returns>
    public static async Task<TResult> MatchAsync<T, TResult>(
        this Task<Option<T>> option,
        Func<T, ValueTask<TResult>> onSome,
        Func<ValueTask<TResult>> onNone) =>
        await (await option.ConfigureAwait(false)).MatchAsync(onSome, onNone).ConfigureAwait(false);

    /// <summary>Some の値への関数か、None のときの関数による非同期の畳み込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <typeparam name="TResult">畳み込んだ値の型</typeparam>
    /// <param name="option">畳み込む Option を返す ValueTask</param>
    /// <param name="onSome">Some の値からの変換</param>
    /// <param name="onNone">None のときの値を作る関数</param>
    /// <returns>どちらかの関数の結果</returns>
    public static async ValueTask<TResult> MatchAsync<T, TResult>(this ValueTask<Option<T>> option, Func<T, TResult> onSome, Func<TResult> onNone) =>
        (await option.ConfigureAwait(false)).Match(onSome, onNone);

    /// <summary>Some の値への関数か、None のときの関数による非同期の畳み込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <typeparam name="TResult">畳み込んだ値の型</typeparam>
    /// <param name="option">畳み込む Option を返す ValueTask</param>
    /// <param name="onSome">Some の値から Task で変換する関数</param>
    /// <param name="onNone">None のときの値を作る Task を返す関数</param>
    /// <returns>どちらかの関数の結果</returns>
    public static async Task<TResult> MatchAsync<T, TResult>(
        this ValueTask<Option<T>> option,
        Func<T, Task<TResult>> onSome,
        Func<Task<TResult>> onNone) =>
        await (await option.ConfigureAwait(false)).MatchAsync(onSome, onNone).ConfigureAwait(false);

    /// <summary>Some の値への関数か、None のときの関数による非同期の畳み込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <typeparam name="TResult">畳み込んだ値の型</typeparam>
    /// <param name="option">畳み込む Option を返す ValueTask</param>
    /// <param name="onSome">Some の値から ValueTask で変換する関数</param>
    /// <param name="onNone">None のときの値を作る ValueTask を返す関数</param>
    /// <returns>どちらかの関数の結果</returns>
    public static async ValueTask<TResult> MatchAsync<T, TResult>(
        this ValueTask<Option<T>> option,
        Func<T, ValueTask<TResult>> onSome,
        Func<ValueTask<TResult>> onNone) =>
        await (await option.ConfigureAwait(false)).MatchAsync(onSome, onNone).ConfigureAwait(false);

    /// <summary>Some の値への関数か、None のときの関数による非同期の畳み込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <typeparam name="TResult">畳み込んだ値の型</typeparam>
    /// <param name="option">畳み込む Option</param>
    /// <param name="onSome">Some の値から Task で変換する関数</param>
    /// <param name="onNone">None のときの値を作る Task を返す関数</param>
    /// <returns>どちらかの関数の結果</returns>
    public static async Task<TResult> MatchAsync<T, TResult>(this Option<T> option, Func<T, Task<TResult>> onSome, Func<Task<TResult>> onNone) =>
        option.IsNone(out var value) ? await onNone().ConfigureAwait(false) : await onSome(value).ConfigureAwait(false);

    /// <summary>Some の値への関数か、None のときの関数による非同期の畳み込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <typeparam name="TResult">畳み込んだ値の型</typeparam>
    /// <param name="option">畳み込む Option</param>
    /// <param name="onSome">Some の値から ValueTask で変換する関数</param>
    /// <param name="onNone">None のときの値を作る ValueTask を返す関数</param>
    /// <returns>どちらかの関数の結果</returns>
    public static async ValueTask<TResult> MatchAsync<T, TResult>(
        this Option<T> option,
        Func<T, ValueTask<TResult>> onSome,
        Func<ValueTask<TResult>> onNone) =>
        option.IsNone(out var value) ? await onNone().ConfigureAwait(false) : await onSome(value).ConfigureAwait(false);
}
