namespace TypeModeling.Domain;

/// <summary>Some の値の写し・連ね・絞りの combinator</summary>
public static class OptionMapping
{
    /// <summary>Some の値だけを写す変換</summary>
    /// <typeparam name="T">変換前の値の型</typeparam>
    /// <typeparam name="TResult">変換後の値の型</typeparam>
    /// <param name="option">変換の対象になる Option</param>
    /// <param name="selector">値を変換する関数</param>
    /// <returns>
    /// Some なら変換した値の Some
    /// None なら None
    /// </returns>
    public static Option<TResult> Map<T, TResult>(
        this Option<T> option,
        Func<T, TResult> selector
    ) => option.IsNone(out var value) ? Option.None : Option.Some(selector(value));

    /// <summary>query 式の select に当たる値の変換</summary>
    /// <typeparam name="T">変換前の値の型</typeparam>
    /// <typeparam name="TResult">変換後の値の型</typeparam>
    /// <param name="option">変換の対象になる Option</param>
    /// <param name="selector">値を変換する関数</param>
    /// <returns>
    /// Some なら変換した値の Some
    /// None なら None
    /// </returns>
    public static Option<TResult> Select<T, TResult>(
        this Option<T> option,
        Func<T, TResult> selector
    ) => option.Map(selector);

    /// <summary>Some のときだけ次の Option へ進む連結</summary>
    /// <typeparam name="T">前段の値の型</typeparam>
    /// <typeparam name="TResult">次の Option の値の型</typeparam>
    /// <param name="option">前段になる Option</param>
    /// <param name="binder">値から次の Option を作る関数</param>
    /// <returns>
    /// Some なら次の Option
    /// None なら次を評価しない None
    /// </returns>
    public static Option<TResult> Bind<T, TResult>(
        this Option<T> option,
        Func<T, Option<TResult>> binder
    ) => option.IsNone(out var value) ? Option.None : binder(value);

    /// <summary>Some のときだけ与えた Option へ移る連結</summary>
    /// <typeparam name="T">前段の値の型</typeparam>
    /// <typeparam name="TResult">次の Option の値の型</typeparam>
    /// <param name="option">前段になる Option</param>
    /// <param name="next">Some のときの Option</param>
    /// <returns>
    /// Some なら与えた Option
    /// None なら None
    /// </returns>
    public static Option<TResult> And<T, TResult>(this Option<T> option, Option<TResult> next) =>
        option.IsNone(out _) ? Option.None : next;

    /// <summary>query 式の二つ目以降の from に当たる連結</summary>
    /// <typeparam name="T">前段の値の型</typeparam>
    /// <typeparam name="TIntermediate">次段の値の型</typeparam>
    /// <typeparam name="TResult">両方の値から作る値の型</typeparam>
    /// <param name="option">前段になる Option</param>
    /// <param name="binder">値から次の Option を作る関数</param>
    /// <param name="project">両方の値から結果の値を作る関数</param>
    /// <returns>両方が Some の場合だけ Some</returns>
    public static Option<TResult> SelectMany<T, TIntermediate, TResult>(
        this Option<T> option,
        Func<T, Option<TIntermediate>> binder,
        Func<T, TIntermediate, TResult> project
    ) =>
        option.IsNone(out var value) || binder(value).IsNone(out var intermediate)
            ? Option.None
            : Option.Some(project(value, intermediate));

    /// <summary>条件を満たさない値を捨てる絞り込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">絞る対象の Option</param>
    /// <param name="predicate">残す値の条件</param>
    /// <returns>
    /// Some で値が条件を満たせばその Some
    /// それ以外は None
    /// </returns>
    public static Option<T> Filter<T>(this Option<T> option, Func<T, bool> predicate) =>
        !option.IsNone(out var value) && predicate(value) ? option : Option.None;

    /// <summary>query 式の where に当たる絞り込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">絞る対象の Option</param>
    /// <param name="predicate">残す値の条件</param>
    /// <returns>
    /// Some で値が条件を満たせばその Some
    /// それ以外は None
    /// </returns>
    public static Option<T> Where<T>(this Option<T> option, Func<T, bool> predicate) =>
        option.Filter(predicate);

    /// <summary>Some の値に動作を当てて元の Option を返す副作用の差し込み</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">動作を当てる Option</param>
    /// <param name="action">Some の値に当てる動作</param>
    /// <returns>元の Option</returns>
    public static Option<T> Tap<T>(this Option<T> option, Action<T> action)
    {
        if (!option.IsNone(out var value))
            action(value);

        return option;
    }

    /// <summary>入れ子の Option の一段への平坦化</summary>
    /// <typeparam name="T">内側の値の型</typeparam>
    /// <param name="option">入れ子の Option</param>
    /// <returns>
    /// 外側が Some なら内側の Option
    /// None なら None
    /// </returns>
    public static Option<T> Flatten<T>(this Option<Option<T>> option) =>
        option.IsNone(out var inner) ? Option.None : inner;
}
