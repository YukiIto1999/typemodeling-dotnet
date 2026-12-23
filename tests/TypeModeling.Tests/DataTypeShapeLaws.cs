using System.Runtime.CompilerServices;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Domain;
using TypeModeling.Specification;

namespace TypeModeling.Tests;

/// <summary>同じ値を別々に構築した三つ組と宣言から決めた順序に照らす構造の法則</summary>
public sealed partial class DataTypeShapeLaws
{
    [Equatable, Comparable]
    private sealed partial class Coordinate
    {
        public Coordinate(int row, int column) => (Row, Column) = (row, column);

        public int Row { get; }
        public int Column { get; }
    }

    [Closed, Comparable]
    private abstract partial record Shape(int Layer)
    {
        public sealed record Square(int Layer, int Side) : Shape(Layer);

        public sealed record Circle(int Layer, int Radius) : Shape(Layer);
    }

    [Union, Comparable]
    private readonly partial struct Choice
    {
        public Choice(Coordinate point) => Value = point;

        public Choice(int number) => Value = number;

        public object Value { get; }
    }

    /// <summary>With・with・union の中身を写して更新する操作での指定しない状態と元の値の保持</summary>
    [Test]
    [Verifies(typeof(DataTypeShapeCapabilities), nameof(DataTypeShapeCapabilities.CopyAndUpdate))]
    public async Task Updates_preserve_unnamed_members_and_leave_the_source_unchanged()
    {
        var point = new Coordinate(1, 2);
        var moved = point.WithRow(3);
        await Assert.That(moved).IsEqualTo(new Coordinate(3, 2));
        await Assert.That(point).IsEqualTo(new Coordinate(1, 2));
        Shape original = new Shape.Square(1, 2);
        var raised = original with { Layer = 3 };
        await Assert.That(raised).IsEqualTo(new Shape.Square(3, 2));
        await Assert.That(original).IsEqualTo(new Shape.Square(1, 2));
        var union = new Choice(point);
        var copy = union;
        var updated = copy.Value switch
        {
            Coordinate coordinate => new Choice(coordinate.WithColumn(4)),
            int number => new Choice(number),
        };
        await Assert.That(updated.Value).IsEqualTo(new Coordinate(1, 4));
        await Assert.That(union.Value).IsEqualTo(new Coordinate(1, 2));
    }

    /// <summary>構造の等価の同値関係
    /// 等しい値の同じ hash
    /// 演算子と二つの Equals の一致</summary>
    [Test]
    [Verifies(
        typeof(DataTypeShapeCapabilities),
        nameof(DataTypeShapeCapabilities.StructuralEquality)
    )]
    public async Task Equality_is_an_equivalence_and_agrees_with_hash_and_operators()
    {
        await CheckEquality<Coordinate>(
            [() => new(1, 2), () => new(1, 3), () => new(2, 2)],
            (x, y) => (x == y, x != y)
        );
        await CheckEquality<Shape>(
            [
                () => new Shape.Square(1, 2),
                () => new Shape.Square(1, 3),
                () => new Shape.Circle(1, 2),
            ],
            (x, y) => (x == y, x != y)
        );
        await CheckEquality<Option<Coordinate>>(
            [
                () => Option.None,
                () => Option.Some(new Coordinate(1, 2)),
                () => Option.Some(new Coordinate(2, 2)),
            ],
            (x, y) => (x == y, x != y)
        );
    }

    /// <summary>宣言の順を期待値とした全ての二つ組と三つ組での全順序と演算子の検査</summary>
    [Test]
    [Verifies(
        typeof(DataTypeShapeCapabilities),
        nameof(DataTypeShapeCapabilities.StructuralOrdering)
    )]
    public async Task Order_is_total_and_lexicographic_and_agrees_with_equality_and_operators()
    {
        await CheckOrder<Coordinate>([new(1, 2), new(1, 3), new(2, 0)], (x, y) =>
            (x < y, x <= y, x > y, x >= y)
        );
        await CheckOrder<Shape>(
            [
                new Shape.Square(1, 2),
                new Shape.Square(1, 3),
                new Shape.Square(2, 0),
                new Shape.Circle(0, 0),
            ],
            (x, y) => (x < y, x <= y, x > y, x >= y)
        );
        await CheckOrder<Choice>(
            [new(new Coordinate(1, 2)), new(new Coordinate(2, 1)), new(0), new(1)],
            (x, y) => (x < y, x <= y, x > y, x >= y)
        );
        var value = new Coordinate(1, 2);
        await Assert.That(value.CompareTo(new Coordinate(1, 2))).IsEqualTo(0);
        await Assert.That(value > null && null < value).IsTrue();
        IComparable comparable = value;
        await Assert.That(comparable.CompareTo(null)).IsPositive();
        await Assert.That(() => comparable.CompareTo(42)).Throws<ArgumentException>();
    }

    private static async Task CheckEquality<T>(
        Func<T>[] values,
        Func<T, T, (bool Equal, bool Different)> operators
    )
        where T : IEquatable<T>
    {
        foreach (var make in values)
        {
            var x = make();
            var y = make();
            var z = make();
            await Assert
                .That(x.Equals(x) && x.Equals(y) && y.Equals(x) && y.Equals(z) && x.Equals(z))
                .IsTrue();
            await Assert.That(x.GetHashCode()).IsEqualTo(y.GetHashCode());
            foreach (var other in values)
            {
                var right = other();
                var equal = make == other;
                await Assert.That(x.Equals(right)).IsEqualTo(equal);
                await Assert.That(x.Equals((object)right)).IsEqualTo(equal);
                await Assert.That(operators(x, right)).IsEqualTo((equal, !equal));
            }
        }
    }

    private static async Task CheckOrder<T>(
        T[] ordered,
        Func<T, T, (bool Less, bool AtMost, bool Greater, bool AtLeast)> operators
    )
        where T : IComparable<T>, IComparable
    {
        for (var i = 0; i < ordered.Length; i++)
        {
            var x = ordered[i];
            for (var j = 0; j < ordered.Length; j++)
            {
                var y = ordered[j];
                var result = Math.Sign(x.CompareTo(y));
                await Assert.That(result).IsEqualTo(i.CompareTo(j));
                await Assert.That(result).IsEqualTo(-Math.Sign(y.CompareTo(x)));
                await Assert.That(result).IsEqualTo(Math.Sign(x.CompareTo((object)y)));
                await Assert.That(result == 0).IsEqualTo(x.Equals(y));
                await Assert
                    .That(operators(x, y))
                    .IsEqualTo((result < 0, result <= 0, result > 0, result >= 0));
                foreach (var z in ordered.Where(z => result <= 0 && y.CompareTo(z) <= 0))
                    await Assert.That(x.CompareTo(z)).IsLessThanOrEqualTo(0);
            }
        }
    }
}
