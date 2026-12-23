namespace TypeModeling.Domain;

/// <summary>結果の列への変換・平坦化・起きえない case を持つ結果からの取り出し</summary>
public static class ResultConversion
{
    /// <summary>
    /// 成功なら成功の値だけを含む列
    /// 失敗なら何も含まない列
    /// </summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">列にする結果</param>
    /// <returns>成功の値を一つ持つ列か空の列</returns>
    /// <exception cref="InvalidOperationException">未初期化の結果</exception>
    public static IEnumerable<TValue> ToEnumerable<TValue, TFailure>(
        this Result<TValue, TFailure> result
    ) => result.IsFailed(out _, out var value) ? Array.Empty<TValue>() : [value];

    /// <summary>成功の値が結果である結果の内側の結果への一段の平坦化</summary>
    /// <typeparam name="TValue">内側の成功値の型</typeparam>
    /// <typeparam name="TFailure">想定内の失敗を表す型</typeparam>
    /// <param name="result">入れ子の結果</param>
    /// <returns>
    /// 成功なら内側の結果
    /// 失敗なら外側の失敗
    /// </returns>
    /// <exception cref="InvalidOperationException">未初期化の結果</exception>
    public static Result<TValue, TFailure> Flatten<TValue, TFailure>(
        this Result<Result<TValue, TFailure>, TFailure> result
    ) => result.IsFailed(out var failed, out var inner) ? failed : inner;

    /// <summary>失敗の型が Never の結果からの成功の値の取り出し</summary>
    /// <typeparam name="TValue">成功値の型</typeparam>
    /// <param name="result">必ず成功する結果</param>
    /// <returns>成功の値</returns>
    /// <exception cref="InvalidOperationException">未初期化の結果</exception>
    public static TValue IntoValue<TValue>(this Result<TValue, Never> result) =>
        result.Match(value => value, _ => throw NeverObserved());

    /// <summary>成功の型が Never の結果からの失敗の値の取り出し</summary>
    /// <typeparam name="TFailure">失敗を表す型</typeparam>
    /// <param name="result">必ず失敗する結果</param>
    /// <returns>失敗の値</returns>
    /// <exception cref="InvalidOperationException">未初期化の結果</exception>
    public static TFailure IntoFailure<TFailure>(this Result<Never, TFailure> result) =>
        result.Match(_ => throw NeverObserved(), failure => failure);

    /// <summary>Never の値を持つ結果を作った欠陥の例外</summary>
    /// <returns>投げる例外</returns>
    private static InvalidOperationException NeverObserved() =>
        new("Never の値を持つ Result を観測した。");
}
