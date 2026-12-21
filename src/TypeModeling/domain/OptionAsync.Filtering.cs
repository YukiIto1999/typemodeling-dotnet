namespace TypeModeling.Domain;

/// <summary>非同期の Option の絞り込みと副作用の差し込み</summary>
public static partial class OptionAsync
{
    /// <summary>条件を満たさない値を捨てる非同期の絞り込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">絞る対象の Option を返す Task</param>
    /// <param name="predicate">残す値の条件</param>
    /// <returns>Some で値が条件を満たせばその Some、それ以外は None</returns>
    public static async Task<Option<T>> FilterAsync<T>(this Task<Option<T>> option, Func<T, bool> predicate) =>
        (await option.ConfigureAwait(false)).Filter(predicate);

    /// <summary>条件を満たさない値を捨てる非同期の絞り込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">絞る対象の Option を返す Task</param>
    /// <param name="predicate">残す値の条件を Task で返す関数</param>
    /// <returns>Some で値が条件を満たせばその Some、それ以外は None</returns>
    public static async Task<Option<T>> FilterAsync<T>(this Task<Option<T>> option, Func<T, Task<bool>> predicate) =>
        await (await option.ConfigureAwait(false)).FilterAsync(predicate).ConfigureAwait(false);

    /// <summary>条件を満たさない値を捨てる非同期の絞り込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">絞る対象の Option を返す Task</param>
    /// <param name="predicate">残す値の条件を ValueTask で返す関数</param>
    /// <returns>Some で値が条件を満たせばその Some、それ以外は None</returns>
    public static async Task<Option<T>> FilterAsync<T>(this Task<Option<T>> option, Func<T, ValueTask<bool>> predicate) =>
        await (await option.ConfigureAwait(false)).FilterAsync(predicate).ConfigureAwait(false);

    /// <summary>条件を満たさない値を捨てる非同期の絞り込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">絞る対象の Option を返す ValueTask</param>
    /// <param name="predicate">残す値の条件</param>
    /// <returns>Some で値が条件を満たせばその Some、それ以外は None</returns>
    public static async ValueTask<Option<T>> FilterAsync<T>(this ValueTask<Option<T>> option, Func<T, bool> predicate) =>
        (await option.ConfigureAwait(false)).Filter(predicate);

    /// <summary>条件を満たさない値を捨てる非同期の絞り込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">絞る対象の Option を返す ValueTask</param>
    /// <param name="predicate">残す値の条件を Task で返す関数</param>
    /// <returns>Some で値が条件を満たせばその Some、それ以外は None</returns>
    public static async Task<Option<T>> FilterAsync<T>(this ValueTask<Option<T>> option, Func<T, Task<bool>> predicate) =>
        await (await option.ConfigureAwait(false)).FilterAsync(predicate).ConfigureAwait(false);

    /// <summary>条件を満たさない値を捨てる非同期の絞り込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">絞る対象の Option を返す ValueTask</param>
    /// <param name="predicate">残す値の条件を ValueTask で返す関数</param>
    /// <returns>Some で値が条件を満たせばその Some、それ以外は None</returns>
    public static async ValueTask<Option<T>> FilterAsync<T>(this ValueTask<Option<T>> option, Func<T, ValueTask<bool>> predicate) =>
        await (await option.ConfigureAwait(false)).FilterAsync(predicate).ConfigureAwait(false);

    /// <summary>条件を満たさない値を捨てる非同期の絞り込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">絞る対象の Option</param>
    /// <param name="predicate">残す値の条件を Task で返す関数</param>
    /// <returns>Some で値が条件を満たせばその Some、それ以外は None</returns>
    public static async Task<Option<T>> FilterAsync<T>(this Option<T> option, Func<T, Task<bool>> predicate) =>
        !option.IsNone(out var value) && await predicate(value).ConfigureAwait(false) ? option : Option.None;

    /// <summary>条件を満たさない値を捨てる非同期の絞り込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">絞る対象の Option</param>
    /// <param name="predicate">残す値の条件を ValueTask で返す関数</param>
    /// <returns>Some で値が条件を満たせばその Some、それ以外は None</returns>
    public static async ValueTask<Option<T>> FilterAsync<T>(this Option<T> option, Func<T, ValueTask<bool>> predicate) =>
        !option.IsNone(out var value) && await predicate(value).ConfigureAwait(false) ? option : Option.None;

    /// <summary>Some の値に動作を当て、元の Option を返す非同期の副作用の差し込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">動作を当てる Option を返す Task</param>
    /// <param name="action">Some の値に当てる動作</param>
    /// <returns>元の Option</returns>
    public static async Task<Option<T>> TapAsync<T>(this Task<Option<T>> option, Action<T> action) =>
        (await option.ConfigureAwait(false)).Tap(action);

    /// <summary>Some の値に動作を当て、元の Option を返す非同期の副作用の差し込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">動作を当てる Option を返す Task</param>
    /// <param name="action">Some の値に当てる Task を返す動作</param>
    /// <returns>元の Option</returns>
    public static async Task<Option<T>> TapAsync<T>(this Task<Option<T>> option, Func<T, Task> action) =>
        await (await option.ConfigureAwait(false)).TapAsync(action).ConfigureAwait(false);

    /// <summary>Some の値に動作を当て、元の Option を返す非同期の副作用の差し込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">動作を当てる Option を返す Task</param>
    /// <param name="action">Some の値に当てる ValueTask を返す動作</param>
    /// <returns>元の Option</returns>
    public static async Task<Option<T>> TapAsync<T>(this Task<Option<T>> option, Func<T, ValueTask> action) =>
        await (await option.ConfigureAwait(false)).TapAsync(action).ConfigureAwait(false);

    /// <summary>Some の値に動作を当て、元の Option を返す非同期の副作用の差し込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">動作を当てる Option を返す ValueTask</param>
    /// <param name="action">Some の値に当てる動作</param>
    /// <returns>元の Option</returns>
    public static async ValueTask<Option<T>> TapAsync<T>(this ValueTask<Option<T>> option, Action<T> action) =>
        (await option.ConfigureAwait(false)).Tap(action);

    /// <summary>Some の値に動作を当て、元の Option を返す非同期の副作用の差し込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">動作を当てる Option を返す ValueTask</param>
    /// <param name="action">Some の値に当てる Task を返す動作</param>
    /// <returns>元の Option</returns>
    public static async Task<Option<T>> TapAsync<T>(this ValueTask<Option<T>> option, Func<T, Task> action) =>
        await (await option.ConfigureAwait(false)).TapAsync(action).ConfigureAwait(false);

    /// <summary>Some の値に動作を当て、元の Option を返す非同期の副作用の差し込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">動作を当てる Option を返す ValueTask</param>
    /// <param name="action">Some の値に当てる ValueTask を返す動作</param>
    /// <returns>元の Option</returns>
    public static async ValueTask<Option<T>> TapAsync<T>(this ValueTask<Option<T>> option, Func<T, ValueTask> action) =>
        await (await option.ConfigureAwait(false)).TapAsync(action).ConfigureAwait(false);

    /// <summary>Some の値に動作を当て、元の Option を返す非同期の副作用の差し込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">動作を当てる Option</param>
    /// <param name="action">Some の値に当てる Task を返す動作</param>
    /// <returns>元の Option</returns>
    public static async Task<Option<T>> TapAsync<T>(this Option<T> option, Func<T, Task> action)
    {
        if (!option.IsNone(out var value))
            await action(value).ConfigureAwait(false);

        return option;
    }

    /// <summary>Some の値に動作を当て、元の Option を返す非同期の副作用の差し込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">動作を当てる Option</param>
    /// <param name="action">Some の値に当てる ValueTask を返す動作</param>
    /// <returns>元の Option</returns>
    public static async ValueTask<Option<T>> TapAsync<T>(this Option<T> option, Func<T, ValueTask> action)
    {
        if (!option.IsNone(out var value))
            await action(value).ConfigureAwait(false);

        return option;
    }
}
