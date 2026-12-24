using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace TypeModeling.Domain;

/// <summary>値を持つ <see cref="Some{T}"/> か値を持たない <see cref="None"/> のどちらか一方を表す C# 15 の union 型</summary>
/// <remarks>
/// 既定値と引数なしの構築の case: <see cref="None"/>
/// 未初期化の状態の不在
/// 常に true の <see cref="HasValue"/>
/// 値の型が比較できるときだけ定まる順序
/// 比較できない値どうしの比較での <see cref="ArgumentException"/>
/// </remarks>
/// <typeparam name="T">Some が持つ値の型</typeparam>
[Union]
[SuppressMessage(
    "Naming",
    "CA1716:Identifiers should not match keywords",
    Justification = "F# と Rust に揃えた仕様の型の名前(Option.Type)である。VB の Option 文との衝突は、VB の利用者が [Option] と括って避けられる。"
)]
public readonly partial struct Option<T>
    : IUnion,
        IEquatable<Option<T>>,
        IComparable<Option<T>>,
        IComparable
{
    /// <summary>
    /// Some を持つかの印
    /// 既定値の false は None
    /// </summary>
    private readonly bool _isSome;

    /// <summary>Some の値</summary>
    private readonly T _value;

    /// <summary>Some の case による構築</summary>
    /// <param name="value">Some の case</param>
    public Option(Some<T> value)
    {
        _isSome = true;
        _value = value.Value;
    }

    /// <summary>None の case による構築</summary>
    /// <param name="value">None の case</param>
    public Option(None value)
    {
        _ = value;
        _isSome = false;
        _value = default!;
    }

    /// <summary>持つ case の値</summary>
    public object Value => _isSome ? new Some<T>(_value) : default(None);

    /// <summary>
    /// case を持つかの判定
    /// 常に true
    /// 理由: 既定値も持つ None
    /// </summary>
    public bool HasValue => true;

    /// <summary>Some の case の取得</summary>
    /// <param name="value">Some の case</param>
    /// <returns>Some なら true</returns>
    public bool TryGetValue(out Some<T> value)
    {
        value = new Some<T>(_value);
        return _isSome;
    }

    /// <summary>None の case の取得</summary>
    /// <param name="value">None の case</param>
    /// <returns>None なら true</returns>
    public bool TryGetValue(out None value)
    {
        value = default;
        return !_isSome;
    }

    /// <summary>None かの判定と Some のときの値の取り出し</summary>
    /// <param name="value">Some のときの値</param>
    /// <returns>None なら true</returns>
    /// <remarks>用途: None を呼び出し元の Option へそのまま返す早期 return</remarks>
    public bool IsNone([MaybeNullWhen(true)] out T value)
    {
        value = _value;
        return !_isSome;
    }

    /// <summary>Some の値への関数か None のときの関数による畳み込み</summary>
    /// <typeparam name="TResult">畳み込んだ値の型</typeparam>
    /// <param name="onSome">Some の値からの変換</param>
    /// <param name="onNone">None のときの値を作る関数</param>
    /// <returns>どちらかの関数の結果</returns>
    public TResult Match<TResult>(Func<T, TResult> onSome, Func<TResult> onNone) =>
        _isSome ? onSome(_value) : onNone();

    /// <summary>Some の値への関数か None のときの値による畳み込み</summary>
    /// <typeparam name="TResult">畳み込んだ値の型</typeparam>
    /// <param name="onSome">Some の値からの変換</param>
    /// <param name="onNone">None のときの値</param>
    /// <returns>
    /// Some なら関数の結果
    /// None なら与えた値
    /// </returns>
    public TResult Match<TResult>(Func<T, TResult> onSome, TResult onNone) =>
        _isSome ? onSome(_value) : onNone;

    /// <summary>Some の値か None のときの代わりの値</summary>
    /// <param name="fallback">None のときの値</param>
    /// <returns>Some の値か代わりの値</returns>
    public T ValueOr(T fallback) => _isSome ? _value : fallback;

    /// <summary>Some の値か None のときに関数で作る代わりの値</summary>
    /// <param name="fallback">None のときの値を作る関数</param>
    /// <returns>Some の値か代わりの値</returns>
    public T ValueOr(Func<T> fallback) => _isSome ? _value : fallback();

    /// <summary>Some で値が条件を満たすかの判定</summary>
    /// <param name="predicate">値の条件</param>
    /// <returns>Some で値が条件を満たせば true</returns>
    public bool Exists(Func<T, bool> predicate) => _isSome && predicate(_value);

    /// <summary>None か値が条件を満たすかの判定</summary>
    /// <param name="predicate">値の条件</param>
    /// <returns>None か値が条件を満たせば true</returns>
    public bool ForAll(Func<T, bool> predicate) => !_isSome || predicate(_value);

    /// <summary>Some の値が与えた値と等しいかの判定</summary>
    /// <param name="value">比べる値</param>
    /// <returns>Some で値が等しければ true</returns>
    public bool Contains(T value) => _isSome && EqualityComparer<T>.Default.Equals(_value, value);

    /// <summary>Some の case から Option への union 変換</summary>
    /// <param name="value">Some の case</param>
    /// <returns>Some の Option</returns>
    public static implicit operator Option<T>(Some<T> value) => new(value);

    /// <summary>None の case から Option への union 変換</summary>
    /// <param name="value">None の case</param>
    /// <returns>None の Option</returns>
    public static implicit operator Option<T>(None value) => new(value);
}
