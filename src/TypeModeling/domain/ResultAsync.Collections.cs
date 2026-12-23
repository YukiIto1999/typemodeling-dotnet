namespace TypeModeling.Domain;

/// <summary>非同期の Result の束ね</summary>
public static partial class ResultAsync
{
    /// <summary>要素を Task で Result に写し、最初の失敗で止める非同期の束ね</summary>
    /// <typeparam name="TSource">要素の型</typeparam>
    /// <typeparam name="TResult">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="source">写す要素の並び</param>
    /// <param name="selector">要素から Result を作る Task を返す関数。最初の失敗の後の要素には呼ばない</param>
    /// <returns>全て成功なら成功値の並び、それ以外は最初の失敗</returns>
    public static async Task<Result<IReadOnlyList<TResult>, TFailure>> TraverseAsync<TSource, TResult, TFailure>(
        this IEnumerable<TSource> source,
        Func<TSource, Task<Result<TResult, TFailure>>> selector)
    {
        var values = new List<TResult>();
        foreach (var item in source)
        {
            if ((await selector(item).ConfigureAwait(false)).IsFailed(out var failed, out var value))
                return failed;

            values.Add(value);
        }

        return Result.Succeeded<IReadOnlyList<TResult>>(values.AsReadOnly());
    }

    /// <summary>要素を ValueTask で Result に写し、最初の失敗で止める非同期の束ね</summary>
    /// <typeparam name="TSource">要素の型</typeparam>
    /// <typeparam name="TResult">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="source">写す要素の並び</param>
    /// <param name="selector">要素から Result を作る ValueTask を返す関数。最初の失敗の後の要素には呼ばない</param>
    /// <returns>全て成功なら成功値の並び、それ以外は最初の失敗</returns>
    public static async ValueTask<Result<IReadOnlyList<TResult>, TFailure>> TraverseAsync<TSource, TResult, TFailure>(
        this IEnumerable<TSource> source,
        Func<TSource, ValueTask<Result<TResult, TFailure>>> selector)
    {
        var values = new List<TResult>();
        foreach (var item in source)
        {
            if ((await selector(item).ConfigureAwait(false)).IsFailed(out var failed, out var value))
                return failed;

            values.Add(value);
        }

        return Result.Succeeded<IReadOnlyList<TResult>>(values.AsReadOnly());
    }
}
