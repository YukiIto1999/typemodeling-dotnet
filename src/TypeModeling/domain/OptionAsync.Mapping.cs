namespace TypeModeling.Domain;

/// <summary>Task と ValueTask の Option と、Task と ValueTask を返す関数に同期の組み合わせ子と同じ意味を与える combinator</summary>
public static partial class OptionAsync
{
    /// <summary>Some の値だけを写す非同期の変換</summary>
    /// <typeparam name="T">変換前の値の型</typeparam>
    /// <typeparam name="TResult">変換後の値の型</typeparam>
    /// <param name="option">変換の対象になる Option を返す Task</param>
    /// <param name="selector">値を変換する関数</param>
    /// <returns>Some なら変換した値の Some、None なら None</returns>
    public static async Task<Option<TResult>> MapAsync<T, TResult>(this Task<Option<T>> option, Func<T, TResult> selector) =>
        (await option.ConfigureAwait(false)).Map(selector);

    /// <summary>Some の値だけを写す非同期の変換</summary>
    /// <typeparam name="T">変換前の値の型</typeparam>
    /// <typeparam name="TResult">変換後の値の型</typeparam>
    /// <param name="option">変換の対象になる Option を返す Task</param>
    /// <param name="selector">値を変換する Task を返す関数</param>
    /// <returns>Some なら変換した値の Some、None なら None</returns>
    public static async Task<Option<TResult>> MapAsync<T, TResult>(this Task<Option<T>> option, Func<T, Task<TResult>> selector) =>
        await (await option.ConfigureAwait(false)).MapAsync(selector).ConfigureAwait(false);

    /// <summary>Some の値だけを写す非同期の変換</summary>
    /// <typeparam name="T">変換前の値の型</typeparam>
    /// <typeparam name="TResult">変換後の値の型</typeparam>
    /// <param name="option">変換の対象になる Option を返す Task</param>
    /// <param name="selector">値を変換する ValueTask を返す関数</param>
    /// <returns>Some なら変換した値の Some、None なら None</returns>
    public static async Task<Option<TResult>> MapAsync<T, TResult>(this Task<Option<T>> option, Func<T, ValueTask<TResult>> selector) =>
        await (await option.ConfigureAwait(false)).MapAsync(selector).ConfigureAwait(false);

    /// <summary>Some の値だけを写す非同期の変換</summary>
    /// <typeparam name="T">変換前の値の型</typeparam>
    /// <typeparam name="TResult">変換後の値の型</typeparam>
    /// <param name="option">変換の対象になる Option を返す ValueTask</param>
    /// <param name="selector">値を変換する関数</param>
    /// <returns>Some なら変換した値の Some、None なら None</returns>
    public static async ValueTask<Option<TResult>> MapAsync<T, TResult>(this ValueTask<Option<T>> option, Func<T, TResult> selector) =>
        (await option.ConfigureAwait(false)).Map(selector);

    /// <summary>Some の値だけを写す非同期の変換</summary>
    /// <typeparam name="T">変換前の値の型</typeparam>
    /// <typeparam name="TResult">変換後の値の型</typeparam>
    /// <param name="option">変換の対象になる Option を返す ValueTask</param>
    /// <param name="selector">値を変換する Task を返す関数</param>
    /// <returns>Some なら変換した値の Some、None なら None</returns>
    public static async Task<Option<TResult>> MapAsync<T, TResult>(this ValueTask<Option<T>> option, Func<T, Task<TResult>> selector) =>
        await (await option.ConfigureAwait(false)).MapAsync(selector).ConfigureAwait(false);

    /// <summary>Some の値だけを写す非同期の変換</summary>
    /// <typeparam name="T">変換前の値の型</typeparam>
    /// <typeparam name="TResult">変換後の値の型</typeparam>
    /// <param name="option">変換の対象になる Option を返す ValueTask</param>
    /// <param name="selector">値を変換する ValueTask を返す関数</param>
    /// <returns>Some なら変換した値の Some、None なら None</returns>
    public static async ValueTask<Option<TResult>> MapAsync<T, TResult>(this ValueTask<Option<T>> option, Func<T, ValueTask<TResult>> selector) =>
        await (await option.ConfigureAwait(false)).MapAsync(selector).ConfigureAwait(false);

    /// <summary>Some の値だけを写す非同期の変換</summary>
    /// <typeparam name="T">変換前の値の型</typeparam>
    /// <typeparam name="TResult">変換後の値の型</typeparam>
    /// <param name="option">変換の対象になる Option</param>
    /// <param name="selector">値を変換する Task を返す関数</param>
    /// <returns>Some なら変換した値の Some、None なら None</returns>
    public static async Task<Option<TResult>> MapAsync<T, TResult>(this Option<T> option, Func<T, Task<TResult>> selector) =>
        option.IsNone(out var value) ? Option.None : Option.Some(await selector(value).ConfigureAwait(false));

    /// <summary>Some の値だけを写す非同期の変換</summary>
    /// <typeparam name="T">変換前の値の型</typeparam>
    /// <typeparam name="TResult">変換後の値の型</typeparam>
    /// <param name="option">変換の対象になる Option</param>
    /// <param name="selector">値を変換する ValueTask を返す関数</param>
    /// <returns>Some なら変換した値の Some、None なら None</returns>
    public static async ValueTask<Option<TResult>> MapAsync<T, TResult>(this Option<T> option, Func<T, ValueTask<TResult>> selector) =>
        option.IsNone(out var value) ? Option.None : Option.Some(await selector(value).ConfigureAwait(false));

    /// <summary>Some のときだけ次の Option へ進む非同期の連結</summary>
    /// <typeparam name="T">前段の値の型</typeparam>
    /// <typeparam name="TResult">次の Option の値の型</typeparam>
    /// <param name="option">前段になる Option を返す Task</param>
    /// <param name="binder">値から次の Option を作る関数</param>
    /// <returns>Some なら次の Option、None なら次を評価しない None</returns>
    public static async Task<Option<TResult>> BindAsync<T, TResult>(this Task<Option<T>> option, Func<T, Option<TResult>> binder) =>
        (await option.ConfigureAwait(false)).Bind(binder);

    /// <summary>Some のときだけ次の Option へ進む非同期の連結</summary>
    /// <typeparam name="T">前段の値の型</typeparam>
    /// <typeparam name="TResult">次の Option の値の型</typeparam>
    /// <param name="option">前段になる Option を返す Task</param>
    /// <param name="binder">値から次の Option を作る Task を返す関数</param>
    /// <returns>Some なら次の Option、None なら次を評価しない None</returns>
    public static async Task<Option<TResult>> BindAsync<T, TResult>(this Task<Option<T>> option, Func<T, Task<Option<TResult>>> binder) =>
        await (await option.ConfigureAwait(false)).BindAsync(binder).ConfigureAwait(false);

    /// <summary>Some のときだけ次の Option へ進む非同期の連結</summary>
    /// <typeparam name="T">前段の値の型</typeparam>
    /// <typeparam name="TResult">次の Option の値の型</typeparam>
    /// <param name="option">前段になる Option を返す Task</param>
    /// <param name="binder">値から次の Option を作る ValueTask を返す関数</param>
    /// <returns>Some なら次の Option、None なら次を評価しない None</returns>
    public static async Task<Option<TResult>> BindAsync<T, TResult>(this Task<Option<T>> option, Func<T, ValueTask<Option<TResult>>> binder) =>
        await (await option.ConfigureAwait(false)).BindAsync(binder).ConfigureAwait(false);

    /// <summary>Some のときだけ次の Option へ進む非同期の連結</summary>
    /// <typeparam name="T">前段の値の型</typeparam>
    /// <typeparam name="TResult">次の Option の値の型</typeparam>
    /// <param name="option">前段になる Option を返す ValueTask</param>
    /// <param name="binder">値から次の Option を作る関数</param>
    /// <returns>Some なら次の Option、None なら次を評価しない None</returns>
    public static async ValueTask<Option<TResult>> BindAsync<T, TResult>(this ValueTask<Option<T>> option, Func<T, Option<TResult>> binder) =>
        (await option.ConfigureAwait(false)).Bind(binder);

    /// <summary>Some のときだけ次の Option へ進む非同期の連結</summary>
    /// <typeparam name="T">前段の値の型</typeparam>
    /// <typeparam name="TResult">次の Option の値の型</typeparam>
    /// <param name="option">前段になる Option を返す ValueTask</param>
    /// <param name="binder">値から次の Option を作る Task を返す関数</param>
    /// <returns>Some なら次の Option、None なら次を評価しない None</returns>
    public static async Task<Option<TResult>> BindAsync<T, TResult>(this ValueTask<Option<T>> option, Func<T, Task<Option<TResult>>> binder) =>
        await (await option.ConfigureAwait(false)).BindAsync(binder).ConfigureAwait(false);

    /// <summary>Some のときだけ次の Option へ進む非同期の連結</summary>
    /// <typeparam name="T">前段の値の型</typeparam>
    /// <typeparam name="TResult">次の Option の値の型</typeparam>
    /// <param name="option">前段になる Option を返す ValueTask</param>
    /// <param name="binder">値から次の Option を作る ValueTask を返す関数</param>
    /// <returns>Some なら次の Option、None なら次を評価しない None</returns>
    public static async ValueTask<Option<TResult>> BindAsync<T, TResult>(this ValueTask<Option<T>> option, Func<T, ValueTask<Option<TResult>>> binder) =>
        await (await option.ConfigureAwait(false)).BindAsync(binder).ConfigureAwait(false);

    /// <summary>Some のときだけ次の Option へ進む非同期の連結</summary>
    /// <typeparam name="T">前段の値の型</typeparam>
    /// <typeparam name="TResult">次の Option の値の型</typeparam>
    /// <param name="option">前段になる Option</param>
    /// <param name="binder">値から次の Option を作る Task を返す関数</param>
    /// <returns>Some なら次の Option、None なら次を評価しない None</returns>
    public static async Task<Option<TResult>> BindAsync<T, TResult>(this Option<T> option, Func<T, Task<Option<TResult>>> binder) =>
        option.IsNone(out var value) ? Option.None : await binder(value).ConfigureAwait(false);

    /// <summary>Some のときだけ次の Option へ進む非同期の連結</summary>
    /// <typeparam name="T">前段の値の型</typeparam>
    /// <typeparam name="TResult">次の Option の値の型</typeparam>
    /// <param name="option">前段になる Option</param>
    /// <param name="binder">値から次の Option を作る ValueTask を返す関数</param>
    /// <returns>Some なら次の Option、None なら次を評価しない None</returns>
    public static async ValueTask<Option<TResult>> BindAsync<T, TResult>(this Option<T> option, Func<T, ValueTask<Option<TResult>>> binder) =>
        option.IsNone(out var value) ? Option.None : await binder(value).ConfigureAwait(false);
}
