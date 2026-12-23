namespace TypeModeling.Domain;

/// <summary>二つ以上の Option の組み合わせと組の Option の分解</summary>
public static partial class OptionZipping
{
    /// <summary>全てが Some のときだけ値を組にする結合</summary>
    /// <typeparam name="T">一つ目の値の型</typeparam>
    /// <typeparam name="TOther">二つ目の値の型</typeparam>
    /// <param name="option">一つ目の Option</param>
    /// <param name="other">二つ目の Option</param>
    /// <returns>
    /// 全てが Some なら値の組の Some
    /// それ以外は None
    /// </returns>
    public static Option<(T, TOther)> Zip<T, TOther>(
        this Option<T> option,
        Option<TOther> other) =>
        option.IsNone(out var value1) ||
            other.IsNone(out var value2)
            ? Option.None
            : Option.Some((value1, value2));

    /// <summary>全てが Some のときだけ値を関数で組み合わせる結合</summary>
    /// <typeparam name="T">一つ目の値の型</typeparam>
    /// <typeparam name="TOther">二つ目の値の型</typeparam>
    /// <typeparam name="TResult">組み合わせた値の型</typeparam>
    /// <param name="option">一つ目の Option</param>
    /// <param name="other">二つ目の Option</param>
    /// <param name="combine">全ての値を組み合わせる関数</param>
    /// <returns>
    /// 全てが Some なら組み合わせた値の Some
    /// それ以外は None
    /// </returns>
    public static Option<TResult> Zip<T, TOther, TResult>(
        this Option<T> option,
        Option<TOther> other,
        Func<T, TOther, TResult> combine) =>
        option.IsNone(out var value1) ||
            other.IsNone(out var value2)
            ? Option.None
            : Option.Some(combine(value1, value2));

    /// <summary>全てが Some のときだけ値を組にする結合</summary>
    /// <typeparam name="T1">一つ目の値の型</typeparam>
    /// <typeparam name="T2">二つ目の値の型</typeparam>
    /// <typeparam name="T3">三つ目の値の型</typeparam>
    /// <param name="first">一つ目の Option</param>
    /// <param name="second">二つ目の Option</param>
    /// <param name="third">三つ目の Option</param>
    /// <returns>
    /// 全てが Some なら値の組の Some
    /// それ以外は None
    /// </returns>
    public static Option<(T1, T2, T3)> Zip<T1, T2, T3>(
        this Option<T1> first,
        Option<T2> second,
        Option<T3> third) =>
        first.IsNone(out var value1) ||
            second.IsNone(out var value2) ||
            third.IsNone(out var value3)
            ? Option.None
            : Option.Some((value1, value2, value3));

    /// <summary>全てが Some のときだけ値を関数で組み合わせる結合</summary>
    /// <typeparam name="T1">一つ目の値の型</typeparam>
    /// <typeparam name="T2">二つ目の値の型</typeparam>
    /// <typeparam name="T3">三つ目の値の型</typeparam>
    /// <typeparam name="TResult">組み合わせた値の型</typeparam>
    /// <param name="first">一つ目の Option</param>
    /// <param name="second">二つ目の Option</param>
    /// <param name="third">三つ目の Option</param>
    /// <param name="combine">全ての値を組み合わせる関数</param>
    /// <returns>
    /// 全てが Some なら組み合わせた値の Some
    /// それ以外は None
    /// </returns>
    public static Option<TResult> Zip<T1, T2, T3, TResult>(
        this Option<T1> first,
        Option<T2> second,
        Option<T3> third,
        Func<T1, T2, T3, TResult> combine) =>
        first.IsNone(out var value1) ||
            second.IsNone(out var value2) ||
            third.IsNone(out var value3)
            ? Option.None
            : Option.Some(combine(value1, value2, value3));

    /// <summary>全てが Some のときだけ値を組にする結合</summary>
    /// <typeparam name="T1">一つ目の値の型</typeparam>
    /// <typeparam name="T2">二つ目の値の型</typeparam>
    /// <typeparam name="T3">三つ目の値の型</typeparam>
    /// <typeparam name="T4">四つ目の値の型</typeparam>
    /// <param name="first">一つ目の Option</param>
    /// <param name="second">二つ目の Option</param>
    /// <param name="third">三つ目の Option</param>
    /// <param name="fourth">四つ目の Option</param>
    /// <returns>
    /// 全てが Some なら値の組の Some
    /// それ以外は None
    /// </returns>
    public static Option<(T1, T2, T3, T4)> Zip<T1, T2, T3, T4>(
        this Option<T1> first,
        Option<T2> second,
        Option<T3> third,
        Option<T4> fourth) =>
        first.IsNone(out var value1) ||
            second.IsNone(out var value2) ||
            third.IsNone(out var value3) ||
            fourth.IsNone(out var value4)
            ? Option.None
            : Option.Some((value1, value2, value3, value4));

    /// <summary>全てが Some のときだけ値を関数で組み合わせる結合</summary>
    /// <typeparam name="T1">一つ目の値の型</typeparam>
    /// <typeparam name="T2">二つ目の値の型</typeparam>
    /// <typeparam name="T3">三つ目の値の型</typeparam>
    /// <typeparam name="T4">四つ目の値の型</typeparam>
    /// <typeparam name="TResult">組み合わせた値の型</typeparam>
    /// <param name="first">一つ目の Option</param>
    /// <param name="second">二つ目の Option</param>
    /// <param name="third">三つ目の Option</param>
    /// <param name="fourth">四つ目の Option</param>
    /// <param name="combine">全ての値を組み合わせる関数</param>
    /// <returns>
    /// 全てが Some なら組み合わせた値の Some
    /// それ以外は None
    /// </returns>
    public static Option<TResult> Zip<T1, T2, T3, T4, TResult>(
        this Option<T1> first,
        Option<T2> second,
        Option<T3> third,
        Option<T4> fourth,
        Func<T1, T2, T3, T4, TResult> combine) =>
        first.IsNone(out var value1) ||
            second.IsNone(out var value2) ||
            third.IsNone(out var value3) ||
            fourth.IsNone(out var value4)
            ? Option.None
            : Option.Some(combine(value1, value2, value3, value4));

    /// <summary>組の Option の Option の組への分解</summary>
    /// <typeparam name="T">一つ目の値の型</typeparam>
    /// <typeparam name="TOther">二つ目の値の型</typeparam>
    /// <param name="option">分ける組の Option</param>
    /// <returns>
    /// Some なら値ごとの Some の組
    /// None なら None の組
    /// </returns>
    public static (Option<T>, Option<TOther>) Unzip<T, TOther>(this Option<(T, TOther)> option)
    {
        if (option.IsNone(out var pair))
            return (Option.None, Option.None);

        return (Option.Some(pair.Item1), Option.Some(pair.Item2));
    }
}
