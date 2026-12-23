namespace TypeModeling.Domain;

/// <summary>非同期の Option の代わりの選択と値の取り出し</summary>
public static partial class OptionAsync
{
    /// <summary>None のときだけ関数で作る Option へ移る非同期の選択</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">最初に見る Option を返す Task</param>
    /// <param name="alternative">None のときの Option を作る関数</param>
    /// <returns>Some ならその Some、None なら関数で作った Option</returns>
    public static async Task<Option<T>> OrElseAsync<T>(this Task<Option<T>> option, Func<Option<T>> alternative) =>
        (await option.ConfigureAwait(false)).OrElse(alternative);

    /// <summary>None のときだけ関数で作る Option へ移る非同期の選択</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">最初に見る Option を返す Task</param>
    /// <param name="alternative">None のときの Option を作る Task を返す関数</param>
    /// <returns>Some ならその Some、None なら関数で作った Option</returns>
    public static async Task<Option<T>> OrElseAsync<T>(this Task<Option<T>> option, Func<Task<Option<T>>> alternative) =>
        await (await option.ConfigureAwait(false)).OrElseAsync(alternative).ConfigureAwait(false);

    /// <summary>None のときだけ関数で作る Option へ移る非同期の選択</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">最初に見る Option を返す Task</param>
    /// <param name="alternative">None のときの Option を作る ValueTask を返す関数</param>
    /// <returns>Some ならその Some、None なら関数で作った Option</returns>
    public static async Task<Option<T>> OrElseAsync<T>(this Task<Option<T>> option, Func<ValueTask<Option<T>>> alternative) =>
        await (await option.ConfigureAwait(false)).OrElseAsync(alternative).ConfigureAwait(false);

    /// <summary>None のときだけ関数で作る Option へ移る非同期の選択</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">最初に見る Option を返す ValueTask</param>
    /// <param name="alternative">None のときの Option を作る関数</param>
    /// <returns>Some ならその Some、None なら関数で作った Option</returns>
    public static async ValueTask<Option<T>> OrElseAsync<T>(this ValueTask<Option<T>> option, Func<Option<T>> alternative) =>
        (await option.ConfigureAwait(false)).OrElse(alternative);

    /// <summary>None のときだけ関数で作る Option へ移る非同期の選択</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">最初に見る Option を返す ValueTask</param>
    /// <param name="alternative">None のときの Option を作る Task を返す関数</param>
    /// <returns>Some ならその Some、None なら関数で作った Option</returns>
    public static async Task<Option<T>> OrElseAsync<T>(this ValueTask<Option<T>> option, Func<Task<Option<T>>> alternative) =>
        await (await option.ConfigureAwait(false)).OrElseAsync(alternative).ConfigureAwait(false);

    /// <summary>None のときだけ関数で作る Option へ移る非同期の選択</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">最初に見る Option を返す ValueTask</param>
    /// <param name="alternative">None のときの Option を作る ValueTask を返す関数</param>
    /// <returns>Some ならその Some、None なら関数で作った Option</returns>
    public static async ValueTask<Option<T>> OrElseAsync<T>(this ValueTask<Option<T>> option, Func<ValueTask<Option<T>>> alternative) =>
        await (await option.ConfigureAwait(false)).OrElseAsync(alternative).ConfigureAwait(false);

    /// <summary>None のときだけ関数で作る Option へ移る非同期の選択</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">最初に見る Option</param>
    /// <param name="alternative">None のときの Option を作る Task を返す関数</param>
    /// <returns>Some ならその Some、None なら関数で作った Option</returns>
    public static async Task<Option<T>> OrElseAsync<T>(this Option<T> option, Func<Task<Option<T>>> alternative) =>
        option.IsNone(out _) ? await alternative().ConfigureAwait(false) : option;

    /// <summary>None のときだけ関数で作る Option へ移る非同期の選択</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">最初に見る Option</param>
    /// <param name="alternative">None のときの Option を作る ValueTask を返す関数</param>
    /// <returns>Some ならその Some、None なら関数で作った Option</returns>
    public static async ValueTask<Option<T>> OrElseAsync<T>(this Option<T> option, Func<ValueTask<Option<T>>> alternative) =>
        option.IsNone(out _) ? await alternative().ConfigureAwait(false) : option;

    /// <summary>Some の値か、None のときの代わりの値の非同期の取り出し</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">値を取り出す Option を返す Task</param>
    /// <param name="fallback">None のときの値</param>
    /// <returns>Some の値か代わりの値</returns>
    public static async Task<T> ValueOrAsync<T>(this Task<Option<T>> option, T fallback) =>
        (await option.ConfigureAwait(false)).ValueOr(fallback);

    /// <summary>Some の値か、None のときの代わりの値の非同期の取り出し</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">値を取り出す Option を返す Task</param>
    /// <param name="fallback">None のときの値を作る関数</param>
    /// <returns>Some の値か代わりの値</returns>
    public static async Task<T> ValueOrAsync<T>(this Task<Option<T>> option, Func<T> fallback) =>
        (await option.ConfigureAwait(false)).ValueOr(fallback);

    /// <summary>Some の値か、None のときの代わりの値の非同期の取り出し</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">値を取り出す Option を返す Task</param>
    /// <param name="fallback">None のときの値を作る Task を返す関数</param>
    /// <returns>Some の値か代わりの値</returns>
    public static async Task<T> ValueOrAsync<T>(this Task<Option<T>> option, Func<Task<T>> fallback) =>
        await (await option.ConfigureAwait(false)).ValueOrAsync(fallback).ConfigureAwait(false);

    /// <summary>Some の値か、None のときの代わりの値の非同期の取り出し</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">値を取り出す Option を返す Task</param>
    /// <param name="fallback">None のときの値を作る ValueTask を返す関数</param>
    /// <returns>Some の値か代わりの値</returns>
    public static async Task<T> ValueOrAsync<T>(this Task<Option<T>> option, Func<ValueTask<T>> fallback) =>
        await (await option.ConfigureAwait(false)).ValueOrAsync(fallback).ConfigureAwait(false);

    /// <summary>Some の値か、None のときの代わりの値の非同期の取り出し</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">値を取り出す Option を返す ValueTask</param>
    /// <param name="fallback">None のときの値</param>
    /// <returns>Some の値か代わりの値</returns>
    public static async ValueTask<T> ValueOrAsync<T>(this ValueTask<Option<T>> option, T fallback) =>
        (await option.ConfigureAwait(false)).ValueOr(fallback);

    /// <summary>Some の値か、None のときの代わりの値の非同期の取り出し</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">値を取り出す Option を返す ValueTask</param>
    /// <param name="fallback">None のときの値を作る関数</param>
    /// <returns>Some の値か代わりの値</returns>
    public static async ValueTask<T> ValueOrAsync<T>(this ValueTask<Option<T>> option, Func<T> fallback) =>
        (await option.ConfigureAwait(false)).ValueOr(fallback);

    /// <summary>Some の値か、None のときの代わりの値の非同期の取り出し</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">値を取り出す Option を返す ValueTask</param>
    /// <param name="fallback">None のときの値を作る Task を返す関数</param>
    /// <returns>Some の値か代わりの値</returns>
    public static async Task<T> ValueOrAsync<T>(this ValueTask<Option<T>> option, Func<Task<T>> fallback) =>
        await (await option.ConfigureAwait(false)).ValueOrAsync(fallback).ConfigureAwait(false);

    /// <summary>Some の値か、None のときの代わりの値の非同期の取り出し</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">値を取り出す Option を返す ValueTask</param>
    /// <param name="fallback">None のときの値を作る ValueTask を返す関数</param>
    /// <returns>Some の値か代わりの値</returns>
    public static async ValueTask<T> ValueOrAsync<T>(this ValueTask<Option<T>> option, Func<ValueTask<T>> fallback) =>
        await (await option.ConfigureAwait(false)).ValueOrAsync(fallback).ConfigureAwait(false);

    /// <summary>Some の値か、None のときの代わりの値の非同期の取り出し</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">値を取り出す Option</param>
    /// <param name="fallback">None のときの値を作る Task を返す関数</param>
    /// <returns>Some の値か代わりの値</returns>
    public static async Task<T> ValueOrAsync<T>(this Option<T> option, Func<Task<T>> fallback) =>
        option.IsNone(out var value) ? await fallback().ConfigureAwait(false) : value;

    /// <summary>Some の値か、None のときの代わりの値の非同期の取り出し</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">値を取り出す Option</param>
    /// <param name="fallback">None のときの値を作る ValueTask を返す関数</param>
    /// <returns>Some の値か代わりの値</returns>
    public static async ValueTask<T> ValueOrAsync<T>(this Option<T> option, Func<ValueTask<T>> fallback) =>
        option.IsNone(out var value) ? await fallback().ConfigureAwait(false) : value;
}
