using System.Collections;
using System.Text.Json.Serialization;

namespace TypeModeling.Domain;

/// <summary>少なくとも一つの要素を持つことを型で保証する不変の並び</summary>
/// <remarks>
/// 常に成功する先頭と末尾の要素の取得
/// 理由: 構築できない空の並び
/// JSON での表現は配列
/// 空の配列は読まない作り
/// 要素の中の一つの object で重なる名前も読まない作り
/// </remarks>
/// <typeparam name="T">要素の型</typeparam>
[JsonConverter(typeof(NonEmptyListJsonConverterFactory))]
public sealed class NonEmptyList<T> : IReadOnlyList<T>, IEquatable<NonEmptyList<T>>
{
    /// <summary>先頭を含む全ての要素</summary>
    private readonly T[] _items;

    /// <summary>空でない要素の配列による構築</summary>
    /// <param name="items">先頭を含む全ての要素</param>
    internal NonEmptyList(T[] items) => _items = items;

    /// <summary>先頭の要素</summary>
    public T Head => _items[0];

    /// <summary>先頭を除く残りの要素</summary>
    /// <remarks>
    /// 要素を写さずに元の並びを見る読み取り専用の並び
    /// 要素が一つなら空
    /// </remarks>
    public IReadOnlyList<T> Tail => new Rest(_items);

    /// <summary>末尾の要素</summary>
    public T Last => _items[_items.Length - 1];

    /// <summary>要素の数</summary>
    public int Count => _items.Length;

    /// <summary>位置による要素の取得</summary>
    /// <param name="index">要素の位置</param>
    /// <returns>指定した位置の要素</returns>
    public T this[int index] => _items[index];

    /// <summary>先頭の要素と残りの要素への分解</summary>
    /// <param name="head">先頭の要素</param>
    /// <param name="tail">先頭を除く残りの要素</param>
    public void Deconstruct(out T head, out IReadOnlyList<T> tail)
    {
        head = Head;
        tail = Tail;
    }

    /// <summary>要素ごとの変換</summary>
    /// <typeparam name="TResult">変換後の要素の型</typeparam>
    /// <param name="selector">要素の変換</param>
    /// <returns>同じ数の要素を持つ空でない並び</returns>
    public NonEmptyList<TResult> Select<TResult>(Func<T, TResult> selector) =>
        new([.. _items.Select(selector)]);

    /// <summary>後ろへの並びの連結</summary>
    /// <param name="other">後ろに連ねる並び</param>
    /// <returns>両方の要素を並べた空でない並び</returns>
    public NonEmptyList<T> Concat(IEnumerable<T> other) => new([.. _items, .. other]);

    /// <summary>要素の列挙</summary>
    /// <returns>先頭から順の列挙子</returns>
    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)_items).GetEnumerator();

    /// <summary>要素の型を問わない列挙</summary>
    /// <returns>先頭から順の列挙子</returns>
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>同じ要素を同じ順に持つかの判定</summary>
    /// <param name="other">比較する相手</param>
    /// <returns>同じ要素を同じ順に持つなら true</returns>
    public bool Equals(NonEmptyList<T>? other) =>
        other is not null && _items.SequenceEqual(other._items);

    /// <summary>同じ要素を同じ順に持つ並びかの判定</summary>
    /// <param name="obj">比較する相手</param>
    /// <returns>同じ要素を同じ順に持つ並びなら true</returns>
    public override bool Equals(object? obj) => obj is NonEmptyList<T> other && Equals(other);

    /// <summary>要素の並びのハッシュ値</summary>
    /// <returns>全ての要素から求めたハッシュ値</returns>
    public override int GetHashCode() =>
        _items
            .Aggregate(new HashCode(), (hash, item) =>
            {
                hash.Add(item);
                return hash;
            })
            .ToHashCode();

    /// <summary>同じ要素を同じ順に持つかの等価演算</summary>
    /// <param name="left">左辺</param>
    /// <param name="right">右辺</param>
    /// <returns>両方が同じ要素を同じ順に持つか両方が null のときの true</returns>
    public static bool operator ==(NonEmptyList<T>? left, NonEmptyList<T>? right) =>
        left is null ? right is null : left.Equals(right);

    /// <summary>違う要素か違う順の要素を持つかの非等価演算</summary>
    /// <param name="left">左辺</param>
    /// <param name="right">右辺</param>
    /// <returns>要素か順が違うか一方だけが null のときの true</returns>
    public static bool operator !=(NonEmptyList<T>? left, NonEmptyList<T>? right) =>
        !(left == right);

    /// <summary>要素の並びの文字列表現</summary>
    /// <returns>要素を並べた文字列</returns>
    public override string ToString() => "[" + string.Join(", ", _items) + "]";

    /// <summary>先頭を除く残りの要素の読み取り専用の view</summary>
    /// <param name="items">先頭を含む全ての要素</param>
    private sealed class Rest(T[] items) : IReadOnlyList<T>
    {
        /// <summary>残りの要素の数</summary>
        public int Count => items.Length - 1;

        /// <summary>残りの中の位置による要素の取得</summary>
        /// <param name="index">残りの中の位置</param>
        /// <returns>指定した位置の要素</returns>
        /// <exception cref="ArgumentOutOfRangeException">残りの範囲の外の位置</exception>
        public T this[int index] =>
            (uint)index < (uint)Count
                ? items[index + 1]
                : throw new ArgumentOutOfRangeException(nameof(index));

        /// <summary>残りの要素の列挙</summary>
        /// <returns>先頭の次から順の列挙子</returns>
        public IEnumerator<T> GetEnumerator()
        {
            for (var index = 1; index < items.Length; index++)
                yield return items[index];
        }

        /// <summary>要素の型を問わない列挙</summary>
        /// <returns>先頭の次から順の列挙子</returns>
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}

/// <summary>空でない並びの構築</summary>
public static class NonEmptyList
{
    /// <summary>先頭と残りの要素による構築</summary>
    /// <typeparam name="T">要素の型</typeparam>
    /// <param name="head">先頭の要素</param>
    /// <param name="tail">残りの要素</param>
    /// <returns>先頭と残りを並べた空でない並び</returns>
    /// <remarks>
    /// tail の params の配列の形
    /// 理由: C# 13 より前の版が params の collection を params として読まないこと
    /// </remarks>
    public static NonEmptyList<T> Create<T>(T head, params T[] tail) => new([head, .. tail]);

    /// <summary>先頭と残りの並びによる構築</summary>
    /// <typeparam name="T">要素の型</typeparam>
    /// <param name="head">先頭の要素</param>
    /// <param name="tail">残りの要素の並び</param>
    /// <returns>先頭と残りを並べた空でない並び</returns>
    /// <remarks>並びを渡す呼び出しと 0.5 で compile した assembly のための params なしの 0.5 の署名</remarks>
    public static NonEmptyList<T> Create<T>(T head, IEnumerable<T> tail) => new([head, .. tail]);

    /// <summary>空でない場合だけの並びの構築</summary>
    /// <typeparam name="T">要素の型</typeparam>
    /// <param name="items">並べる要素</param>
    /// <returns>
    /// 要素があれば空でない並び
    /// なければ null
    /// </returns>
    public static NonEmptyList<T>? FromSequence<T>(IEnumerable<T> items)
    {
        T[] array = [.. items];
        return array.Length == 0 ? null : new NonEmptyList<T>(array);
    }
}
