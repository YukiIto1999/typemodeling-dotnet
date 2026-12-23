namespace TypeModeling.Domain;

/// <summary>非同期の Option の query 式と束ね</summary>
public static partial class OptionAsync
{
    /// <summary>query 式の select に当たる、非同期の Option の値の変換</summary>
    /// <typeparam name="T">変換前の値の型</typeparam>
    /// <typeparam name="TResult">変換後の値の型</typeparam>
    /// <param name="option">変換の対象になる Option を返す Task</param>
    /// <param name="selector">値を変換する関数</param>
    /// <returns>Some なら変換した値の Some、None なら None</returns>
    public static async Task<Option<TResult>> Select<T, TResult>(this Task<Option<T>> option, Func<T, TResult> selector) =>
        (await option.ConfigureAwait(false)).Map(selector);

    /// <summary>query 式の select に当たる、非同期の Option の値の変換</summary>
    /// <typeparam name="T">変換前の値の型</typeparam>
    /// <typeparam name="TResult">変換後の値の型</typeparam>
    /// <param name="option">変換の対象になる Option を返す ValueTask</param>
    /// <param name="selector">値を変換する関数</param>
    /// <returns>Some なら変換した値の Some、None なら None</returns>
    public static async ValueTask<Option<TResult>> Select<T, TResult>(this ValueTask<Option<T>> option, Func<T, TResult> selector) =>
        (await option.ConfigureAwait(false)).Map(selector);

    /// <summary>query 式の二つ目以降の from に当たる非同期の連結</summary>
    /// <typeparam name="T">前段の値の型</typeparam>
    /// <typeparam name="TIntermediate">次段の値の型</typeparam>
    /// <typeparam name="TResult">両方の値から作る値の型</typeparam>
    /// <param name="option">前段になる Option を返す Task</param>
    /// <param name="binder">値から次の Option を作る関数</param>
    /// <param name="project">両方の値から結果の値を作る関数</param>
    /// <returns>両方が Some の場合だけ Some</returns>
    public static async Task<Option<TResult>> SelectMany<T, TIntermediate, TResult>(
        this Task<Option<T>> option,
        Func<T, Option<TIntermediate>> binder,
        Func<T, TIntermediate, TResult> project) =>
        (await option.ConfigureAwait(false)).SelectMany(binder, project);

    /// <summary>query 式の二つ目以降の from に当たる非同期の連結</summary>
    /// <typeparam name="T">前段の値の型</typeparam>
    /// <typeparam name="TIntermediate">次段の値の型</typeparam>
    /// <typeparam name="TResult">両方の値から作る値の型</typeparam>
    /// <param name="option">前段になる Option を返す Task</param>
    /// <param name="binder">値から次の Option を作る Task を返す関数</param>
    /// <param name="project">両方の値から結果の値を作る関数</param>
    /// <returns>両方が Some の場合だけ Some</returns>
    public static async Task<Option<TResult>> SelectMany<T, TIntermediate, TResult>(
        this Task<Option<T>> option,
        Func<T, Task<Option<TIntermediate>>> binder,
        Func<T, TIntermediate, TResult> project) =>
        await (await option.ConfigureAwait(false)).SelectMany(binder, project).ConfigureAwait(false);

    /// <summary>query 式の二つ目以降の from に当たる非同期の連結</summary>
    /// <typeparam name="T">前段の値の型</typeparam>
    /// <typeparam name="TIntermediate">次段の値の型</typeparam>
    /// <typeparam name="TResult">両方の値から作る値の型</typeparam>
    /// <param name="option">前段になる Option を返す Task</param>
    /// <param name="binder">値から次の Option を作る ValueTask を返す関数</param>
    /// <param name="project">両方の値から結果の値を作る関数</param>
    /// <returns>両方が Some の場合だけ Some</returns>
    public static async Task<Option<TResult>> SelectMany<T, TIntermediate, TResult>(
        this Task<Option<T>> option,
        Func<T, ValueTask<Option<TIntermediate>>> binder,
        Func<T, TIntermediate, TResult> project) =>
        await (await option.ConfigureAwait(false)).SelectMany(binder, project).ConfigureAwait(false);

    /// <summary>query 式の二つ目以降の from に当たる非同期の連結</summary>
    /// <typeparam name="T">前段の値の型</typeparam>
    /// <typeparam name="TIntermediate">次段の値の型</typeparam>
    /// <typeparam name="TResult">両方の値から作る値の型</typeparam>
    /// <param name="option">前段になる Option を返す ValueTask</param>
    /// <param name="binder">値から次の Option を作る関数</param>
    /// <param name="project">両方の値から結果の値を作る関数</param>
    /// <returns>両方が Some の場合だけ Some</returns>
    public static async ValueTask<Option<TResult>> SelectMany<T, TIntermediate, TResult>(
        this ValueTask<Option<T>> option,
        Func<T, Option<TIntermediate>> binder,
        Func<T, TIntermediate, TResult> project) =>
        (await option.ConfigureAwait(false)).SelectMany(binder, project);

    /// <summary>query 式の二つ目以降の from に当たる非同期の連結</summary>
    /// <typeparam name="T">前段の値の型</typeparam>
    /// <typeparam name="TIntermediate">次段の値の型</typeparam>
    /// <typeparam name="TResult">両方の値から作る値の型</typeparam>
    /// <param name="option">前段になる Option を返す ValueTask</param>
    /// <param name="binder">値から次の Option を作る Task を返す関数</param>
    /// <param name="project">両方の値から結果の値を作る関数</param>
    /// <returns>両方が Some の場合だけ Some</returns>
    public static async Task<Option<TResult>> SelectMany<T, TIntermediate, TResult>(
        this ValueTask<Option<T>> option,
        Func<T, Task<Option<TIntermediate>>> binder,
        Func<T, TIntermediate, TResult> project) =>
        await (await option.ConfigureAwait(false)).SelectMany(binder, project).ConfigureAwait(false);

    /// <summary>query 式の二つ目以降の from に当たる非同期の連結</summary>
    /// <typeparam name="T">前段の値の型</typeparam>
    /// <typeparam name="TIntermediate">次段の値の型</typeparam>
    /// <typeparam name="TResult">両方の値から作る値の型</typeparam>
    /// <param name="option">前段になる Option を返す ValueTask</param>
    /// <param name="binder">値から次の Option を作る ValueTask を返す関数</param>
    /// <param name="project">両方の値から結果の値を作る関数</param>
    /// <returns>両方が Some の場合だけ Some</returns>
    public static async ValueTask<Option<TResult>> SelectMany<T, TIntermediate, TResult>(
        this ValueTask<Option<T>> option,
        Func<T, ValueTask<Option<TIntermediate>>> binder,
        Func<T, TIntermediate, TResult> project) =>
        await (await option.ConfigureAwait(false)).SelectMany(binder, project).ConfigureAwait(false);

    /// <summary>query 式の二つ目以降の from に当たる非同期の連結</summary>
    /// <typeparam name="T">前段の値の型</typeparam>
    /// <typeparam name="TIntermediate">次段の値の型</typeparam>
    /// <typeparam name="TResult">両方の値から作る値の型</typeparam>
    /// <param name="option">前段になる Option</param>
    /// <param name="binder">値から次の Option を作る Task を返す関数</param>
    /// <param name="project">両方の値から結果の値を作る関数</param>
    /// <returns>両方が Some の場合だけ Some</returns>
    public static async Task<Option<TResult>> SelectMany<T, TIntermediate, TResult>(
        this Option<T> option,
        Func<T, Task<Option<TIntermediate>>> binder,
        Func<T, TIntermediate, TResult> project)
    {
        if (option.IsNone(out var value) || (await binder(value).ConfigureAwait(false)).IsNone(out var intermediate))
            return Option.None;

        return Option.Some(project(value, intermediate));
    }

    /// <summary>query 式の二つ目以降の from に当たる非同期の連結</summary>
    /// <typeparam name="T">前段の値の型</typeparam>
    /// <typeparam name="TIntermediate">次段の値の型</typeparam>
    /// <typeparam name="TResult">両方の値から作る値の型</typeparam>
    /// <param name="option">前段になる Option</param>
    /// <param name="binder">値から次の Option を作る ValueTask を返す関数</param>
    /// <param name="project">両方の値から結果の値を作る関数</param>
    /// <returns>両方が Some の場合だけ Some</returns>
    public static async ValueTask<Option<TResult>> SelectMany<T, TIntermediate, TResult>(
        this Option<T> option,
        Func<T, ValueTask<Option<TIntermediate>>> binder,
        Func<T, TIntermediate, TResult> project)
    {
        if (option.IsNone(out var value) || (await binder(value).ConfigureAwait(false)).IsNone(out var intermediate))
            return Option.None;

        return Option.Some(project(value, intermediate));
    }

    /// <summary>要素を Task で Option に写し、最初の None で止める非同期の束ね</summary>
    /// <typeparam name="TSource">元の要素の型</typeparam>
    /// <typeparam name="TResult">写した値の型</typeparam>
    /// <param name="source">元の要素の並び</param>
    /// <param name="selector">要素を Option に写す Task を返す関数</param>
    /// <returns>全て Some なら値の並びの Some、それ以外は None。最初の None の後の要素は評価しない</returns>
    public static async Task<Option<IReadOnlyList<TResult>>> TraverseAsync<TSource, TResult>(
        this IEnumerable<TSource> source,
        Func<TSource, Task<Option<TResult>>> selector)
    {
        var values = new List<TResult>();
        foreach (var item in source)
        {
            if ((await selector(item).ConfigureAwait(false)).IsNone(out var value))
                return Option.None;

            values.Add(value);
        }

        return Option.Some<IReadOnlyList<TResult>>(values.AsReadOnly());
    }

    /// <summary>要素を ValueTask で Option に写し、最初の None で止める非同期の束ね</summary>
    /// <typeparam name="TSource">元の要素の型</typeparam>
    /// <typeparam name="TResult">写した値の型</typeparam>
    /// <param name="source">元の要素の並び</param>
    /// <param name="selector">要素を Option に写す ValueTask を返す関数</param>
    /// <returns>全て Some なら値の並びの Some、それ以外は None。最初の None の後の要素は評価しない</returns>
    public static async ValueTask<Option<IReadOnlyList<TResult>>> TraverseAsync<TSource, TResult>(
        this IEnumerable<TSource> source,
        Func<TSource, ValueTask<Option<TResult>>> selector)
    {
        var values = new List<TResult>();
        foreach (var item in source)
        {
            if ((await selector(item).ConfigureAwait(false)).IsNone(out var value))
                return Option.None;

            values.Add(value);
        }

        return Option.Some<IReadOnlyList<TResult>>(values.AsReadOnly());
    }
}
