// 参照型の union の Value への照合の union への照合での書き換え
// case の値に当たる pattern のそのままと他の { Value: p } に包んだ同じ値への当たり
//@ requires CSharp8
//@ prints circle|circle|round,square 2|square|other
//# shared
using System.Linq;
using System.Runtime.CompilerServices;

public sealed class Circle { }

public readonly struct Square
{
    public Square(int side) { Side = side; }

    public int Side { get; }
}

[Union]
public sealed class Shape : IUnion
{
    public Shape(Circle value) { Value = value; }

    public Shape(Square value) { Value = value; }

    public object? Value { get; }
}

public static partial class Probe
{
    public static string Run() =>
        string.Join(",", new[] { new Shape(new Circle()), new Shape(new Square(2)) }.Select(shape => InExpression(shape) + "|" + InStatement(shape) + "|" + InIs(shape)));
}
//# form ValueMatching
public static partial class Probe
{
    private static string InExpression(Shape shape) =>
        shape.Value switch
        {
            Circle _ => "circle",
            Square { Side: var side } => "square " + side,
            var other => "other " + other,
        };

    private static string InStatement(Shape shape)
    {
        switch (shape.Value)
        {
            case Circle _:
                return "circle";
            default:
                return "square";
        }
    }

    private static string InIs(Shape shape) => shape.Value is Circle ? "round" : "other";
}
//# form UnionMatching
public static partial class Probe
{
    private static string InExpression(Shape shape) =>
        shape switch
        {
            Circle _ => "circle",
            Square { Side: var side } => "square " + side,
            { Value: var other } => "other " + other,
        };

    private static string InStatement(Shape shape)
    {
        switch (shape)
        {
            case Circle _:
                return "circle";
            default:
                return "square";
        }
    }

    private static string InIs(Shape shape) => shape is Circle ? "round" : "other";
}
