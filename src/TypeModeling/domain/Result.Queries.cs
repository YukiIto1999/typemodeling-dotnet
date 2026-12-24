namespace TypeModeling.Domain;

/// <summary>Result の値の取り出しと値についての問い</summary>
public readonly partial struct Result<TValue, TFailure>
{
    /// <summary>
    /// 畳み込み
    /// 成功なら成功の値への関数の結果
    /// 失敗なら初期の状態
    /// </summary>
    /// <typeparam name="TResult">畳み込んだ値の型</typeparam>
    /// <param name="onSucceeded">成功の値からの変換</param>
    /// <param name="onFailed">失敗のときの値</param>
    /// <returns>
    /// 成功なら変換の結果
    /// 失敗なら <paramref name="onFailed"/>
    /// </returns>
    /// <exception cref="InvalidOperationException">未初期化の結果</exception>
    public TResult Match<TResult>(Func<TValue, TResult> onSucceeded, TResult onFailed)
    {
        EnsureInitialized();
        return _tag == SucceededTag ? onSucceeded(_value) : onFailed;
    }

    /// <summary>
    /// 取り出し
    /// 成功なら成功の値
    /// 失敗なら代わりの値
    /// </summary>
    /// <param name="fallback">失敗のときの値</param>
    /// <returns>成功の値か <paramref name="fallback"/></returns>
    /// <exception cref="InvalidOperationException">未初期化の結果</exception>
    public TValue ValueOr(TValue fallback)
    {
        EnsureInitialized();
        return _tag == SucceededTag ? _value : fallback;
    }

    /// <summary>
    /// 取り出し
    /// 成功なら成功の値
    /// 失敗なら失敗の値から作った値
    /// </summary>
    /// <param name="fallback">
    /// 失敗の値から代わりの値を作る関数
    /// 成功なら呼ばない関数
    /// </param>
    /// <returns>成功の値か <paramref name="fallback"/> の結果</returns>
    /// <exception cref="InvalidOperationException">未初期化の結果</exception>
    public TValue ValueOr(Func<TFailure, TValue> fallback)
    {
        EnsureInitialized();
        return _tag == SucceededTag ? _value : fallback(_failure);
    }

    /// <summary>成功で値が条件を満たすかの問い</summary>
    /// <param name="predicate">成功の値への条件</param>
    /// <returns>成功で条件を満たせば true</returns>
    /// <exception cref="InvalidOperationException">未初期化の結果</exception>
    public bool Exists(Func<TValue, bool> predicate)
    {
        EnsureInitialized();
        return _tag == SucceededTag && predicate(_value);
    }

    /// <summary>失敗で値が条件を満たすかの問い</summary>
    /// <param name="predicate">失敗の値への条件</param>
    /// <returns>失敗で条件を満たせば true</returns>
    /// <exception cref="InvalidOperationException">未初期化の結果</exception>
    public bool ExistsFailure(Func<TFailure, bool> predicate)
    {
        EnsureInitialized();
        return _tag == FailedTag && predicate(_failure);
    }

    /// <summary>失敗か成功の値が条件を満たすかの問い</summary>
    /// <param name="predicate">成功の値への条件</param>
    /// <returns>失敗か成功で条件を満たすときの true</returns>
    /// <exception cref="InvalidOperationException">未初期化の結果</exception>
    public bool ForAll(Func<TValue, bool> predicate)
    {
        EnsureInitialized();
        return _tag == FailedTag || predicate(_value);
    }

    /// <summary>成功の値が与えた値と等しいかの問い</summary>
    /// <param name="value">比べる値</param>
    /// <returns>成功で値が等しければ true</returns>
    /// <exception cref="InvalidOperationException">未初期化の結果</exception>
    public bool Contains(TValue value)
    {
        EnsureInitialized();
        return _tag == SucceededTag && EqualityComparer<TValue>.Default.Equals(_value, value);
    }
}
