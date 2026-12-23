using CsCheck;
using TUnit.Core;
using TypeModeling.Domain;
using TypeModeling.Specification;

namespace TypeModeling.Tests;

/// <summary>空でない並びの構築と値の等価の property 検証</summary>
public sealed class NonEmptyListLaws
{
    /// <summary>先頭と残りからの構築と要素の順序の保持</summary>
    [Test]
    [Verifies(typeof(NonEmptyListCapabilities), nameof(NonEmptyListCapabilities.Construction))]
    public void Create_keeps_the_head_first_and_the_tail_in_order()
    {
        Gen.Int.Select(Gen.Int.Array[0, 5])
            .Sample(
                (head, tail) =>
                {
                    var list = NonEmptyList.Create(head, tail);
                    return list.Head == head
                        && list.Count == tail.Length + 1
                        && list.Skip(1).SequenceEqual(tail);
                }
            );
    }

    /// <summary>先頭と末尾の要素と先頭を除く残りの要素の取得</summary>
    [Test]
    [Verifies(typeof(NonEmptyListCapabilities), nameof(NonEmptyListCapabilities.Declaration))]
    public void Head_Last_and_Tail_return_both_ends_and_the_rest()
    {
        Gen.Int.Select(Gen.Int.Array[0, 5])
            .Sample(
                (head, tail) =>
                {
                    var list = NonEmptyList.Create(head, tail);
                    var rest = list.Tail;
                    return list.Head == head
                        && list.Last == (tail.Length == 0 ? head : tail[^1])
                        && rest.Count == tail.Length
                        && rest.SequenceEqual(tail)
                        && Enumerable.Range(0, rest.Count).All(index => rest[index] == tail[index]);
                }
            );
        _ = Expect.Throws<ArgumentOutOfRangeException>(() => NonEmptyList.Create(1, 2).Tail[1]);
        _ = Expect.Throws<ArgumentOutOfRangeException>(() => NonEmptyList.Create(1, 2).Tail[-1]);
    }

    /// <summary>先頭の要素と残りの要素への分解</summary>
    [Test]
    [Verifies(typeof(NonEmptyListCapabilities), nameof(NonEmptyListCapabilities.Deconstruction))]
    public void Deconstruct_binds_the_head_and_the_rest()
    {
        Gen.Int.Select(Gen.Int.Array[0, 5])
            .Sample(
                (head, tail) =>
                {
                    var (first, rest) = NonEmptyList.Create(head, tail);
                    return first == head && rest.SequenceEqual(tail);
                }
            );
    }

    /// <summary>空の並びの拒否と空でない並びの受理</summary>
    [Test]
    [Verifies(typeof(NonEmptyListCapabilities), nameof(NonEmptyListCapabilities.FromSequence))]
    public void FromSequence_rejects_only_the_empty_sequence()
    {
        Gen.Int.Array[0, 5]
            .Sample(items =>
                items.Length == 0
                    ? NonEmptyList.FromSequence(items) is null
                    : NonEmptyList.FromSequence(items) is { } list && list.SequenceEqual(items)
            );
    }

    /// <summary>同じ要素を同じ順に持つ並びの等価とハッシュ値の一致</summary>
    [Test]
    [Verifies(typeof(NonEmptyListCapabilities), nameof(NonEmptyListCapabilities.Equality))]
    public void Lists_with_the_same_items_are_equal_and_hash_alike()
    {
        Gen.Int.Select(Gen.Int.Array[0, 5])
            .Sample(
                (head, tail) =>
                {
                    var first = NonEmptyList.Create(head, tail);
                    var second = NonEmptyList.Create(head, [.. tail]);
                    return first.Equals(second) && first.GetHashCode() == second.GetHashCode();
                }
            );
    }

    /// <summary>要素の違う並びと null との非等価</summary>
    [Test]
    [Verifies(typeof(NonEmptyListCapabilities), nameof(NonEmptyListCapabilities.Equality))]
    public void Lists_with_other_items_or_null_are_not_equal()
    {
        Gen.Int.Select(Gen.Int.Array[0, 5])
            .Sample(
                (head, tail) =>
                {
                    var list = NonEmptyList.Create(head, tail);
                    var longer = list.Concat([head]);
                    return !list.Equals(null)
                        && !list.Equals(longer)
                        && !list.Equals((object)head)
                        && list.GetHashCode() != longer.GetHashCode();
                }
            );
    }

    /// <summary>別の instance でも同じ要素を同じ順に持てば == が真で != が偽になる等価演算</summary>
    [Test]
    [Verifies(typeof(NonEmptyListCapabilities), nameof(NonEmptyListCapabilities.Equality))]
    public void Equality_operators_compare_separate_lists_by_their_items()
    {
        Gen.Int.Select(Gen.Int.Array[0, 5])
            .Sample(
                (head, tail) =>
                {
                    var first = NonEmptyList.Create(head, tail);
                    var second = NonEmptyList.Create(head, [.. tail]);
                    return !ReferenceEquals(first, second)
                        && Operators(first, second) == (true, false);
                }
            );
    }

    /// <summary>要素の値か数か順のどれかが違う並びの == が偽で != が真になる等価演算</summary>
    [Test]
    [Verifies(typeof(NonEmptyListCapabilities), nameof(NonEmptyListCapabilities.Equality))]
    public async Task Equality_operators_separate_lists_with_other_items()
    {
        Gen.Int.Select(Gen.Int.Array[0, 5])
            .Sample(
                (head, tail) =>
                {
                    var list = NonEmptyList.Create(head, tail);
                    var otherHead = NonEmptyList.Create(unchecked(head + 1), tail);
                    var longer = list.Concat([head]);
                    return Operators(list, otherHead) == (false, true)
                        && Operators(list, longer) == (false, true);
                }
            );
        await Assert
            .That(Operators(NonEmptyList.Create(1, 2), NonEmptyList.Create(2, 1)) == (false, true))
            .IsTrue();
    }

    /// <summary>片側だけが null なら非等価で両側が null なら等価になる等価演算</summary>
    [Test]
    [Verifies(typeof(NonEmptyListCapabilities), nameof(NonEmptyListCapabilities.Equality))]
    public async Task Equality_operators_treat_null_as_equal_only_to_null()
    {
        Gen.Int.Select(Gen.Int.Array[0, 5])
            .Sample(
                (head, tail) =>
                {
                    var list = NonEmptyList.Create(head, tail);
                    var missing = NonEmptyList.FromSequence(Array.Empty<int>());
                    return Operators(list, missing) == (false, true)
                        && Operators(missing, list) == (false, true);
                }
            );
        var left = NonEmptyList.FromSequence(Array.Empty<int>());
        var right = NonEmptyList.FromSequence(Enumerable.Empty<int>());
        await Assert.That(Operators(left, right) == (true, false)).IsTrue();
    }

    /// <summary>二つの並びへの == と != の結果</summary>
    /// <param name="left">左辺</param>
    /// <param name="right">右辺</param>
    /// <returns>== の結果と != の結果の組</returns>
    private static (bool Equal, bool Unequal) Operators(
        NonEmptyList<int>? left,
        NonEmptyList<int>? right
    ) => (left == right, left != right);

    /// <summary>要素を並べた文字列表現</summary>
    [Test]
    public void ToString_lists_the_items_in_order()
    {
        Gen.Int.Select(Gen.Int.Array[0, 5])
            .Sample(
                (head, tail) =>
                    NonEmptyList.Create(head, tail).ToString()
                    == "[" + string.Join(", ", [head, .. tail]) + "]"
            );
    }

    /// <summary>要素ごとの変換と連結の要素数の保持</summary>
    [Test]
    public void Select_and_Concat_preserve_the_items()
    {
        Gen.Int.Select(Gen.Int.Array[0, 5])
            .Sample(
                (head, tail) =>
                {
                    var list = NonEmptyList.Create(head, tail);
                    return list.Select(item => item * 2)
                            .SequenceEqual(Enumerable.Select(list, item => item * 2))
                        && list.Concat(tail).Count == list.Count + tail.Length;
                }
            );
    }
}
