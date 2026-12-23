namespace TypeModeling.Domain;

/// <summary>null を取りうる参照型の値と Option の相互変換</summary>
/// <remarks>
/// 値型の版と同じ名前の別の static class への配置
/// 型引数の制約による候補の選別での呼び分け
/// </remarks>
public static class OptionNullableReferences
{
    /// <summary>null を None に他の値を Some に写す変換</summary>
    /// <typeparam name="T">参照型の値の型</typeparam>
    /// <param name="value">null を取りうる値</param>
    /// <returns>
    /// null なら None
    /// 他は値の Some
    /// </returns>
    public static Option<T> ToOption<T>(this T? value)
        where T : class =>
        value is null ? Option.None : Option.Some(value);

    /// <summary>None を null に Some を値に写す変換</summary>
    /// <typeparam name="T">参照型の値の型</typeparam>
    /// <param name="option">変換する Option</param>
    /// <returns>
    /// None なら null
    /// Some なら値
    /// </returns>
    public static T? ToNullable<T>(this Option<T> option)
        where T : class =>
        option.IsNone(out var value) ? null : value;
}
