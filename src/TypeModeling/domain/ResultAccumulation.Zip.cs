namespace TypeModeling.Domain;

/// <summary>三つから八つの結果の全ての失敗を集める組合せ</summary>
public static partial class ResultAccumulation
{
    /// <summary>三つの結果の成功値の組合せと全ての失敗の収集</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="T1">一つ目の成功値の型</typeparam>
    /// <typeparam name="T2">二つ目の成功値の型</typeparam>
    /// <typeparam name="T3">三つ目の成功値の型</typeparam>
    /// <typeparam name="TResult">組み合わせた値の型</typeparam>
    /// <param name="first">一つ目の結果</param>
    /// <param name="second">二つ目の結果</param>
    /// <param name="third">三つ目の結果</param>
    /// <param name="combine">全ての成功値の組合せ</param>
    /// <returns>
    /// 全て成功なら組み合わせた値
    /// それ以外は起きた順の全ての失敗
    /// </returns>
    public static Result<TResult, NonEmptyList<TFailure>> Zip<TFailure, T1, T2, T3, TResult>(
        this Result<T1, TFailure> first,
        Result<T2, TFailure> second,
        Result<T3, TFailure> third,
        Func<T1, T2, T3, TResult> combine
    )
    {
        List<TFailure>? failures = null;
        var value1 = Take(first, ref failures);
        var value2 = Take(second, ref failures);
        var value3 = Take(third, ref failures);
        return failures is null
            ? Result.Succeeded(combine(value1!, value2!, value3!))
            : Collected<TResult, TFailure>(failures);
    }

    /// <summary>四つの結果の成功値の組合せと全ての失敗の収集</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="T1">一つ目の成功値の型</typeparam>
    /// <typeparam name="T2">二つ目の成功値の型</typeparam>
    /// <typeparam name="T3">三つ目の成功値の型</typeparam>
    /// <typeparam name="T4">四つ目の成功値の型</typeparam>
    /// <typeparam name="TResult">組み合わせた値の型</typeparam>
    /// <param name="first">一つ目の結果</param>
    /// <param name="second">二つ目の結果</param>
    /// <param name="third">三つ目の結果</param>
    /// <param name="fourth">四つ目の結果</param>
    /// <param name="combine">全ての成功値の組合せ</param>
    /// <returns>
    /// 全て成功なら組み合わせた値
    /// それ以外は起きた順の全ての失敗
    /// </returns>
    public static Result<TResult, NonEmptyList<TFailure>> Zip<TFailure, T1, T2, T3, T4, TResult>(
        this Result<T1, TFailure> first,
        Result<T2, TFailure> second,
        Result<T3, TFailure> third,
        Result<T4, TFailure> fourth,
        Func<T1, T2, T3, T4, TResult> combine
    )
    {
        List<TFailure>? failures = null;
        var value1 = Take(first, ref failures);
        var value2 = Take(second, ref failures);
        var value3 = Take(third, ref failures);
        var value4 = Take(fourth, ref failures);
        return failures is null
            ? Result.Succeeded(combine(value1!, value2!, value3!, value4!))
            : Collected<TResult, TFailure>(failures);
    }

    /// <summary>五つの結果の成功値の組合せと全ての失敗の収集</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="T1">一つ目の成功値の型</typeparam>
    /// <typeparam name="T2">二つ目の成功値の型</typeparam>
    /// <typeparam name="T3">三つ目の成功値の型</typeparam>
    /// <typeparam name="T4">四つ目の成功値の型</typeparam>
    /// <typeparam name="T5">五つ目の成功値の型</typeparam>
    /// <typeparam name="TResult">組み合わせた値の型</typeparam>
    /// <param name="first">一つ目の結果</param>
    /// <param name="second">二つ目の結果</param>
    /// <param name="third">三つ目の結果</param>
    /// <param name="fourth">四つ目の結果</param>
    /// <param name="fifth">五つ目の結果</param>
    /// <param name="combine">全ての成功値の組合せ</param>
    /// <returns>
    /// 全て成功なら組み合わせた値
    /// それ以外は起きた順の全ての失敗
    /// </returns>
    public static Result<TResult, NonEmptyList<TFailure>> Zip<
        TFailure,
        T1,
        T2,
        T3,
        T4,
        T5,
        TResult
    >(
        this Result<T1, TFailure> first,
        Result<T2, TFailure> second,
        Result<T3, TFailure> third,
        Result<T4, TFailure> fourth,
        Result<T5, TFailure> fifth,
        Func<T1, T2, T3, T4, T5, TResult> combine
    )
    {
        List<TFailure>? failures = null;
        var value1 = Take(first, ref failures);
        var value2 = Take(second, ref failures);
        var value3 = Take(third, ref failures);
        var value4 = Take(fourth, ref failures);
        var value5 = Take(fifth, ref failures);
        return failures is null
            ? Result.Succeeded(combine(value1!, value2!, value3!, value4!, value5!))
            : Collected<TResult, TFailure>(failures);
    }

    /// <summary>六つの結果の成功値の組合せと全ての失敗の収集</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="T1">一つ目の成功値の型</typeparam>
    /// <typeparam name="T2">二つ目の成功値の型</typeparam>
    /// <typeparam name="T3">三つ目の成功値の型</typeparam>
    /// <typeparam name="T4">四つ目の成功値の型</typeparam>
    /// <typeparam name="T5">五つ目の成功値の型</typeparam>
    /// <typeparam name="T6">六つ目の成功値の型</typeparam>
    /// <typeparam name="TResult">組み合わせた値の型</typeparam>
    /// <param name="first">一つ目の結果</param>
    /// <param name="second">二つ目の結果</param>
    /// <param name="third">三つ目の結果</param>
    /// <param name="fourth">四つ目の結果</param>
    /// <param name="fifth">五つ目の結果</param>
    /// <param name="sixth">六つ目の結果</param>
    /// <param name="combine">全ての成功値の組合せ</param>
    /// <returns>
    /// 全て成功なら組み合わせた値
    /// それ以外は起きた順の全ての失敗
    /// </returns>
    public static Result<TResult, NonEmptyList<TFailure>> Zip<
        TFailure,
        T1,
        T2,
        T3,
        T4,
        T5,
        T6,
        TResult
    >(
        this Result<T1, TFailure> first,
        Result<T2, TFailure> second,
        Result<T3, TFailure> third,
        Result<T4, TFailure> fourth,
        Result<T5, TFailure> fifth,
        Result<T6, TFailure> sixth,
        Func<T1, T2, T3, T4, T5, T6, TResult> combine
    )
    {
        List<TFailure>? failures = null;
        var value1 = Take(first, ref failures);
        var value2 = Take(second, ref failures);
        var value3 = Take(third, ref failures);
        var value4 = Take(fourth, ref failures);
        var value5 = Take(fifth, ref failures);
        var value6 = Take(sixth, ref failures);
        return failures is null
            ? Result.Succeeded(combine(value1!, value2!, value3!, value4!, value5!, value6!))
            : Collected<TResult, TFailure>(failures);
    }

    /// <summary>七つの結果の成功値の組合せと全ての失敗の収集</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="T1">一つ目の成功値の型</typeparam>
    /// <typeparam name="T2">二つ目の成功値の型</typeparam>
    /// <typeparam name="T3">三つ目の成功値の型</typeparam>
    /// <typeparam name="T4">四つ目の成功値の型</typeparam>
    /// <typeparam name="T5">五つ目の成功値の型</typeparam>
    /// <typeparam name="T6">六つ目の成功値の型</typeparam>
    /// <typeparam name="T7">七つ目の成功値の型</typeparam>
    /// <typeparam name="TResult">組み合わせた値の型</typeparam>
    /// <param name="first">一つ目の結果</param>
    /// <param name="second">二つ目の結果</param>
    /// <param name="third">三つ目の結果</param>
    /// <param name="fourth">四つ目の結果</param>
    /// <param name="fifth">五つ目の結果</param>
    /// <param name="sixth">六つ目の結果</param>
    /// <param name="seventh">七つ目の結果</param>
    /// <param name="combine">全ての成功値の組合せ</param>
    /// <returns>
    /// 全て成功なら組み合わせた値
    /// それ以外は起きた順の全ての失敗
    /// </returns>
    public static Result<TResult, NonEmptyList<TFailure>> Zip<
        TFailure,
        T1,
        T2,
        T3,
        T4,
        T5,
        T6,
        T7,
        TResult
    >(
        this Result<T1, TFailure> first,
        Result<T2, TFailure> second,
        Result<T3, TFailure> third,
        Result<T4, TFailure> fourth,
        Result<T5, TFailure> fifth,
        Result<T6, TFailure> sixth,
        Result<T7, TFailure> seventh,
        Func<T1, T2, T3, T4, T5, T6, T7, TResult> combine
    )
    {
        List<TFailure>? failures = null;
        var value1 = Take(first, ref failures);
        var value2 = Take(second, ref failures);
        var value3 = Take(third, ref failures);
        var value4 = Take(fourth, ref failures);
        var value5 = Take(fifth, ref failures);
        var value6 = Take(sixth, ref failures);
        var value7 = Take(seventh, ref failures);
        return failures is null
            ? Result.Succeeded(
                combine(value1!, value2!, value3!, value4!, value5!, value6!, value7!)
            )
            : Collected<TResult, TFailure>(failures);
    }

    /// <summary>八つの結果の成功値の組合せと全ての失敗の収集</summary>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <typeparam name="T1">一つ目の成功値の型</typeparam>
    /// <typeparam name="T2">二つ目の成功値の型</typeparam>
    /// <typeparam name="T3">三つ目の成功値の型</typeparam>
    /// <typeparam name="T4">四つ目の成功値の型</typeparam>
    /// <typeparam name="T5">五つ目の成功値の型</typeparam>
    /// <typeparam name="T6">六つ目の成功値の型</typeparam>
    /// <typeparam name="T7">七つ目の成功値の型</typeparam>
    /// <typeparam name="T8">八つ目の成功値の型</typeparam>
    /// <typeparam name="TResult">組み合わせた値の型</typeparam>
    /// <param name="first">一つ目の結果</param>
    /// <param name="second">二つ目の結果</param>
    /// <param name="third">三つ目の結果</param>
    /// <param name="fourth">四つ目の結果</param>
    /// <param name="fifth">五つ目の結果</param>
    /// <param name="sixth">六つ目の結果</param>
    /// <param name="seventh">七つ目の結果</param>
    /// <param name="eighth">八つ目の結果</param>
    /// <param name="combine">全ての成功値の組合せ</param>
    /// <returns>
    /// 全て成功なら組み合わせた値
    /// それ以外は起きた順の全ての失敗
    /// </returns>
    public static Result<TResult, NonEmptyList<TFailure>> Zip<
        TFailure,
        T1,
        T2,
        T3,
        T4,
        T5,
        T6,
        T7,
        T8,
        TResult
    >(
        this Result<T1, TFailure> first,
        Result<T2, TFailure> second,
        Result<T3, TFailure> third,
        Result<T4, TFailure> fourth,
        Result<T5, TFailure> fifth,
        Result<T6, TFailure> sixth,
        Result<T7, TFailure> seventh,
        Result<T8, TFailure> eighth,
        Func<T1, T2, T3, T4, T5, T6, T7, T8, TResult> combine
    )
    {
        List<TFailure>? failures = null;
        var value1 = Take(first, ref failures);
        var value2 = Take(second, ref failures);
        var value3 = Take(third, ref failures);
        var value4 = Take(fourth, ref failures);
        var value5 = Take(fifth, ref failures);
        var value6 = Take(sixth, ref failures);
        var value7 = Take(seventh, ref failures);
        var value8 = Take(eighth, ref failures);
        return failures is null
            ? Result.Succeeded(
                combine(value1!, value2!, value3!, value4!, value5!, value6!, value7!, value8!)
            )
            : Collected<TResult, TFailure>(failures);
    }
}
