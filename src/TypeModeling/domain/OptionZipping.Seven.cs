namespace TypeModeling.Domain;

/// <summary>七つと八つの Option の組み合わせ</summary>
public static partial class OptionZipping
{
    /// <summary>全てが Some のときだけ値を組にする結合</summary>
    /// <typeparam name="T1">一つ目の値の型</typeparam>
    /// <typeparam name="T2">二つ目の値の型</typeparam>
    /// <typeparam name="T3">三つ目の値の型</typeparam>
    /// <typeparam name="T4">四つ目の値の型</typeparam>
    /// <typeparam name="T5">五つ目の値の型</typeparam>
    /// <typeparam name="T6">六つ目の値の型</typeparam>
    /// <typeparam name="T7">七つ目の値の型</typeparam>
    /// <param name="first">一つ目の Option</param>
    /// <param name="second">二つ目の Option</param>
    /// <param name="third">三つ目の Option</param>
    /// <param name="fourth">四つ目の Option</param>
    /// <param name="fifth">五つ目の Option</param>
    /// <param name="sixth">六つ目の Option</param>
    /// <param name="seventh">七つ目の Option</param>
    /// <returns>
    /// 全てが Some なら値の組の Some
    /// それ以外は None
    /// </returns>
    public static Option<(T1, T2, T3, T4, T5, T6, T7)> Zip<T1, T2, T3, T4, T5, T6, T7>(
        this Option<T1> first,
        Option<T2> second,
        Option<T3> third,
        Option<T4> fourth,
        Option<T5> fifth,
        Option<T6> sixth,
        Option<T7> seventh) =>
        first.IsNone(out var value1) ||
            second.IsNone(out var value2) ||
            third.IsNone(out var value3) ||
            fourth.IsNone(out var value4) ||
            fifth.IsNone(out var value5) ||
            sixth.IsNone(out var value6) ||
            seventh.IsNone(out var value7)
            ? Option.None
            : Option.Some((value1, value2, value3, value4, value5, value6, value7));

    /// <summary>全てが Some のときだけ値を関数で組み合わせる結合</summary>
    /// <typeparam name="T1">一つ目の値の型</typeparam>
    /// <typeparam name="T2">二つ目の値の型</typeparam>
    /// <typeparam name="T3">三つ目の値の型</typeparam>
    /// <typeparam name="T4">四つ目の値の型</typeparam>
    /// <typeparam name="T5">五つ目の値の型</typeparam>
    /// <typeparam name="T6">六つ目の値の型</typeparam>
    /// <typeparam name="T7">七つ目の値の型</typeparam>
    /// <typeparam name="TResult">組み合わせた値の型</typeparam>
    /// <param name="first">一つ目の Option</param>
    /// <param name="second">二つ目の Option</param>
    /// <param name="third">三つ目の Option</param>
    /// <param name="fourth">四つ目の Option</param>
    /// <param name="fifth">五つ目の Option</param>
    /// <param name="sixth">六つ目の Option</param>
    /// <param name="seventh">七つ目の Option</param>
    /// <param name="combine">全ての値を組み合わせる関数</param>
    /// <returns>
    /// 全てが Some なら組み合わせた値の Some
    /// それ以外は None
    /// </returns>
    public static Option<TResult> Zip<T1, T2, T3, T4, T5, T6, T7, TResult>(
        this Option<T1> first,
        Option<T2> second,
        Option<T3> third,
        Option<T4> fourth,
        Option<T5> fifth,
        Option<T6> sixth,
        Option<T7> seventh,
        Func<T1, T2, T3, T4, T5, T6, T7, TResult> combine) =>
        first.IsNone(out var value1) ||
            second.IsNone(out var value2) ||
            third.IsNone(out var value3) ||
            fourth.IsNone(out var value4) ||
            fifth.IsNone(out var value5) ||
            sixth.IsNone(out var value6) ||
            seventh.IsNone(out var value7)
            ? Option.None
            : Option.Some(combine(value1, value2, value3, value4, value5, value6, value7));

    /// <summary>全てが Some のときだけ値を組にする結合</summary>
    /// <typeparam name="T1">一つ目の値の型</typeparam>
    /// <typeparam name="T2">二つ目の値の型</typeparam>
    /// <typeparam name="T3">三つ目の値の型</typeparam>
    /// <typeparam name="T4">四つ目の値の型</typeparam>
    /// <typeparam name="T5">五つ目の値の型</typeparam>
    /// <typeparam name="T6">六つ目の値の型</typeparam>
    /// <typeparam name="T7">七つ目の値の型</typeparam>
    /// <typeparam name="T8">八つ目の値の型</typeparam>
    /// <param name="first">一つ目の Option</param>
    /// <param name="second">二つ目の Option</param>
    /// <param name="third">三つ目の Option</param>
    /// <param name="fourth">四つ目の Option</param>
    /// <param name="fifth">五つ目の Option</param>
    /// <param name="sixth">六つ目の Option</param>
    /// <param name="seventh">七つ目の Option</param>
    /// <param name="eighth">八つ目の Option</param>
    /// <returns>
    /// 全てが Some なら値の組の Some
    /// それ以外は None
    /// </returns>
    public static Option<(T1, T2, T3, T4, T5, T6, T7, T8)> Zip<T1, T2, T3, T4, T5, T6, T7, T8>(
        this Option<T1> first,
        Option<T2> second,
        Option<T3> third,
        Option<T4> fourth,
        Option<T5> fifth,
        Option<T6> sixth,
        Option<T7> seventh,
        Option<T8> eighth) =>
        first.IsNone(out var value1) ||
            second.IsNone(out var value2) ||
            third.IsNone(out var value3) ||
            fourth.IsNone(out var value4) ||
            fifth.IsNone(out var value5) ||
            sixth.IsNone(out var value6) ||
            seventh.IsNone(out var value7) ||
            eighth.IsNone(out var value8)
            ? Option.None
            : Option.Some((value1, value2, value3, value4, value5, value6, value7, value8));

    /// <summary>全てが Some のときだけ値を関数で組み合わせる結合</summary>
    /// <typeparam name="T1">一つ目の値の型</typeparam>
    /// <typeparam name="T2">二つ目の値の型</typeparam>
    /// <typeparam name="T3">三つ目の値の型</typeparam>
    /// <typeparam name="T4">四つ目の値の型</typeparam>
    /// <typeparam name="T5">五つ目の値の型</typeparam>
    /// <typeparam name="T6">六つ目の値の型</typeparam>
    /// <typeparam name="T7">七つ目の値の型</typeparam>
    /// <typeparam name="T8">八つ目の値の型</typeparam>
    /// <typeparam name="TResult">組み合わせた値の型</typeparam>
    /// <param name="first">一つ目の Option</param>
    /// <param name="second">二つ目の Option</param>
    /// <param name="third">三つ目の Option</param>
    /// <param name="fourth">四つ目の Option</param>
    /// <param name="fifth">五つ目の Option</param>
    /// <param name="sixth">六つ目の Option</param>
    /// <param name="seventh">七つ目の Option</param>
    /// <param name="eighth">八つ目の Option</param>
    /// <param name="combine">全ての値を組み合わせる関数</param>
    /// <returns>
    /// 全てが Some なら組み合わせた値の Some
    /// それ以外は None
    /// </returns>
    public static Option<TResult> Zip<T1, T2, T3, T4, T5, T6, T7, T8, TResult>(
        this Option<T1> first,
        Option<T2> second,
        Option<T3> third,
        Option<T4> fourth,
        Option<T5> fifth,
        Option<T6> sixth,
        Option<T7> seventh,
        Option<T8> eighth,
        Func<T1, T2, T3, T4, T5, T6, T7, T8, TResult> combine) =>
        first.IsNone(out var value1) ||
            second.IsNone(out var value2) ||
            third.IsNone(out var value3) ||
            fourth.IsNone(out var value4) ||
            fifth.IsNone(out var value5) ||
            sixth.IsNone(out var value6) ||
            seventh.IsNone(out var value7) ||
            eighth.IsNone(out var value8)
            ? Option.None
            : Option.Some(combine(value1, value2, value3, value4, value5, value6, value7, value8));
}
