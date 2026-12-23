namespace TypeModeling.Domain;

/// <summary>Result の順序</summary>
public readonly partial struct Result<TValue, TFailure>
{
    /// <summary>
    /// Succeeded を Failed より前に置く比較
    /// 同じ case どうしは値の順序
    /// </summary>
    /// <param name="other">比較する相手</param>
    /// <returns>
    /// この Result が前なら負
    /// 同じなら 0
    /// 後なら正
    /// </returns>
    /// <exception cref="ArgumentException">比較できない値どうしの比較</exception>
    /// <exception cref="InvalidOperationException">比較対象に含まれる未初期化の結果</exception>
    public int CompareTo(Result<TValue, TFailure> other)
    {
        EnsureInitialized();
        other.EnsureInitialized();
        if (_tag != other._tag)
            return _tag.CompareTo(other._tag);

        return _tag == SucceededTag
            ? Comparer<TValue>.Default.Compare(_value, other._value)
            : Comparer<TFailure>.Default.Compare(_failure, other._failure);
    }

    /// <summary>Result 以外と混ざる並びのための比較</summary>
    /// <param name="obj">
    /// 比較する相手
    /// null はどの初期化済みの Result よりも前
    /// </param>
    /// <returns>
    /// この Result が前なら負
    /// 同じなら 0
    /// 後なら正
    /// </returns>
    /// <remarks>相手が null か Result 以外でも先に行うこの Result の未初期化の確認</remarks>
    /// <exception cref="ArgumentException">初期化済みの Result と Result 以外との比較か比較できない値どうしの比較</exception>
    /// <exception cref="InvalidOperationException">比較対象に含まれる未初期化の結果</exception>
    public int CompareTo(object? obj)
    {
        EnsureInitialized();
        return obj switch
        {
            null => 1,
            Result<TValue, TFailure> other => CompareTo(other),
            _ => throw new ArgumentException("同じ型の Result とだけ比べられる。", nameof(obj)),
        };
    }

    /// <summary>左辺が右辺より前かの比較</summary>
    /// <param name="left">左辺</param>
    /// <param name="right">右辺</param>
    /// <returns>左辺が前なら true</returns>
    /// <exception cref="ArgumentException">比較できない値どうしの比較</exception>
    /// <exception cref="InvalidOperationException">比較対象に含まれる未初期化の結果</exception>
    public static bool operator <(Result<TValue, TFailure> left, Result<TValue, TFailure> right) =>
        left.CompareTo(right) < 0;

    /// <summary>左辺が右辺より前か同じかの比較</summary>
    /// <param name="left">左辺</param>
    /// <param name="right">右辺</param>
    /// <returns>左辺が前か同じなら true</returns>
    /// <exception cref="ArgumentException">比較できない値どうしの比較</exception>
    /// <exception cref="InvalidOperationException">比較対象に含まれる未初期化の結果</exception>
    public static bool operator <=(Result<TValue, TFailure> left, Result<TValue, TFailure> right) =>
        left.CompareTo(right) <= 0;

    /// <summary>左辺が右辺より後かの比較</summary>
    /// <param name="left">左辺</param>
    /// <param name="right">右辺</param>
    /// <returns>左辺が後なら true</returns>
    /// <exception cref="ArgumentException">比較できない値どうしの比較</exception>
    /// <exception cref="InvalidOperationException">比較対象に含まれる未初期化の結果</exception>
    public static bool operator >(Result<TValue, TFailure> left, Result<TValue, TFailure> right) =>
        left.CompareTo(right) > 0;

    /// <summary>左辺が右辺より後か同じかの比較</summary>
    /// <param name="left">左辺</param>
    /// <param name="right">右辺</param>
    /// <returns>左辺が後か同じなら true</returns>
    /// <exception cref="ArgumentException">比較できない値どうしの比較</exception>
    /// <exception cref="InvalidOperationException">比較対象に含まれる未初期化の結果</exception>
    public static bool operator >=(Result<TValue, TFailure> left, Result<TValue, TFailure> right) =>
        left.CompareTo(right) >= 0;
}
