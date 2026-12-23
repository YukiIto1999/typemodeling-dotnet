namespace TypeModeling.Domain;

/// <summary>Option の等価・順序・文字列表現</summary>
public readonly partial struct Option<T>
{
    /// <summary>ともに None かともに Some で値が等しいかの判定</summary>
    /// <param name="other">比較する相手</param>
    /// <returns>同じ case で値が等しければ true</returns>
    public bool Equals(Option<T> other) =>
        _isSome == other._isSome
        && (!_isSome || EqualityComparer<T>.Default.Equals(_value, other._value));

    /// <summary>同じ case と値を持つ Option かの判定</summary>
    /// <param name="obj">比較する相手</param>
    /// <returns>同じ case で値が等しい Option なら true</returns>
    public override bool Equals(object? obj) => obj is Option<T> other && Equals(other);

    /// <summary>case と値のハッシュ値</summary>
    /// <returns>
    /// None なら 0
    /// Some なら値から求めたハッシュ値
    /// </returns>
    public override int GetHashCode() => _isSome ? HashCode.Combine(_isSome, _value) : 0;

    /// <summary>持つ case の文字列表現</summary>
    /// <returns>
    /// Some なら case と値
    /// None なら case の名前
    /// </returns>
    public override string ToString() =>
        _isSome ? new Some<T>(_value).ToString() : default(None).ToString();

    /// <summary>
    /// None を Some より前に置く比較
    /// Some どうしは値の順序
    /// </summary>
    /// <param name="other">比較する相手</param>
    /// <returns>
    /// この Option が前なら負
    /// 同じなら 0
    /// 後なら正
    /// </returns>
    /// <exception cref="ArgumentException">比較できない値どうしの比較</exception>
    public int CompareTo(Option<T> other)
    {
        if (_isSome && other._isSome)
            return Comparer<T>.Default.Compare(_value, other._value);

        return _isSome.CompareTo(other._isSome);
    }

    /// <summary>Option 以外と混ざる並びのための比較</summary>
    /// <param name="obj">
    /// 比較する相手
    /// null はどの Option よりも前
    /// </param>
    /// <returns>
    /// この Option が前なら負
    /// 同じなら 0
    /// 後なら正
    /// </returns>
    /// <exception cref="ArgumentException">Option 以外との比較か比較できない値どうしの比較</exception>
    public int CompareTo(object? obj) =>
        obj switch
        {
            null => 1,
            Option<T> other => CompareTo(other),
            _ => throw new ArgumentException("同じ型の Option とだけ比べられる。", nameof(obj)),
        };

    /// <summary>同じ case と値を持つかの等価演算</summary>
    /// <param name="left">左辺</param>
    /// <param name="right">右辺</param>
    /// <returns>同じ case で値が等しければ true</returns>
    public static bool operator ==(Option<T> left, Option<T> right) => left.Equals(right);

    /// <summary>違う case か違う値を持つかの非等価演算</summary>
    /// <param name="left">左辺</param>
    /// <param name="right">右辺</param>
    /// <returns>違う case か値なら true</returns>
    public static bool operator !=(Option<T> left, Option<T> right) => !left.Equals(right);

    /// <summary>左辺が右辺より前かの比較</summary>
    /// <param name="left">左辺</param>
    /// <param name="right">右辺</param>
    /// <returns>左辺が前なら true</returns>
    /// <exception cref="ArgumentException">比較できない値どうしの比較</exception>
    public static bool operator <(Option<T> left, Option<T> right) => left.CompareTo(right) < 0;

    /// <summary>左辺が右辺より前か同じかの比較</summary>
    /// <param name="left">左辺</param>
    /// <param name="right">右辺</param>
    /// <returns>左辺が前か同じなら true</returns>
    /// <exception cref="ArgumentException">比較できない値どうしの比較</exception>
    public static bool operator <=(Option<T> left, Option<T> right) => left.CompareTo(right) <= 0;

    /// <summary>左辺が右辺より後かの比較</summary>
    /// <param name="left">左辺</param>
    /// <param name="right">右辺</param>
    /// <returns>左辺が後なら true</returns>
    /// <exception cref="ArgumentException">比較できない値どうしの比較</exception>
    public static bool operator >(Option<T> left, Option<T> right) => left.CompareTo(right) > 0;

    /// <summary>左辺が右辺より後か同じかの比較</summary>
    /// <param name="left">左辺</param>
    /// <param name="right">右辺</param>
    /// <returns>左辺が後か同じなら true</returns>
    /// <exception cref="ArgumentException">比較できない値どうしの比較</exception>
    public static bool operator >=(Option<T> left, Option<T> right) => left.CompareTo(right) >= 0;
}
