namespace TypeModeling.Domain;

/// <summary>Option の並びの束ねと Option の列としての扱い</summary>
public static class OptionCollections
{
    /// <summary>最初の None で止める Option の並びの束ね</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="options">束ねる Option の並び</param>
    /// <returns>
    /// 全て Some なら値の並びの Some
    /// それ以外は None
    /// </returns>
    public static Option<IReadOnlyList<T>> Sequence<T>(this IEnumerable<Option<T>> options)
    {
        var values = new List<T>();
        foreach (var option in options)
        {
            if (option.IsNone(out var value))
                return Option.None;

            values.Add(value);
        }

        return Option.Some<IReadOnlyList<T>>(values.AsReadOnly());
    }

    /// <summary>要素を Option に写して最初の None で止める束ね</summary>
    /// <typeparam name="TSource">元の要素の型</typeparam>
    /// <typeparam name="TResult">写した値の型</typeparam>
    /// <param name="source">元の要素の並び</param>
    /// <param name="selector">要素を Option に写す関数</param>
    /// <returns>
    /// 全て Some なら値の並びの Some
    /// それ以外は None
    /// </returns>
    public static Option<IReadOnlyList<TResult>> Traverse<TSource, TResult>(
        this IEnumerable<TSource> source,
        Func<TSource, Option<TResult>> selector
    )
    {
        var values = new List<TResult>();
        foreach (var item in source)
        {
            if (selector(item).IsNone(out var value))
                return Option.None;

            values.Add(value);
        }

        return Option.Some<IReadOnlyList<TResult>>(values.AsReadOnly());
    }

    /// <summary>
    /// Some なら値だけを含む列
    /// None なら何も含まない列
    /// </summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">列として扱う Option</param>
    /// <returns>Some の値だけを含む列か空の列</returns>
    public static IEnumerable<T> ToEnumerable<T>(this Option<T> option) =>
        option.IsNone(out var value) ? Array.Empty<T>() : [value];
}
