namespace TypeModeling.Domain;

/// <summary>None のときの代わりと二つの Option の選び方の combinator</summary>
public static class OptionAlternatives
{
    /// <summary>None のときだけ与えた Option へ移る選択</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">最初に見る Option</param>
    /// <param name="alternative">None のときの Option</param>
    /// <returns>
    /// Some ならその Some
    /// None なら与えた Option
    /// </returns>
    public static Option<T> Or<T>(this Option<T> option, Option<T> alternative) =>
        option.IsNone(out _) ? alternative : option;

    /// <summary>None のときだけ関数で作る Option へ移る選択</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">最初に見る Option</param>
    /// <param name="alternative">None のときの Option を作る関数</param>
    /// <returns>
    /// Some ならその Some
    /// None なら関数で作った Option
    /// </returns>
    public static Option<T> OrElse<T>(this Option<T> option, Func<Option<T>> alternative) =>
        option.IsNone(out _) ? alternative() : option;

    /// <summary>ちょうど一方が Some のときだけの選択</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">一つ目の Option</param>
    /// <param name="other">二つ目の Option</param>
    /// <returns>
    /// ちょうど一方が Some ならその Some
    /// それ以外は None
    /// </returns>
    public static Option<T> Xor<T>(this Option<T> option, Option<T> other) =>
        (option.IsNone(out _), other.IsNone(out _)) switch
        {
            (false, true) => option,
            (true, false) => other,
            _ => Option.None,
        };

    /// <summary>Some の値どうしの組み合わせと一方だけの Some の選択</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="option">一つ目の Option</param>
    /// <param name="other">二つ目の Option</param>
    /// <param name="combine">両方の値を組み合わせる関数</param>
    /// <returns>
    /// 両方が Some なら組み合わせた値
    /// 一方だけが Some ならその Some
    /// 両方 None なら None
    /// </returns>
    public static Option<T> Reduce<T>(this Option<T> option, Option<T> other, Func<T, T, T> combine)
    {
        if (option.IsNone(out var value))
            return other;

        return other.IsNone(out var otherValue) ? option : Option.Some(combine(value, otherValue));
    }
}
