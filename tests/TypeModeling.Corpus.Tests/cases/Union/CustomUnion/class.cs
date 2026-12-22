// UnionAttribute を持つ class も union の型で、in の引数一つの作成の member も case 型を定める
//@ prints circle,square
//# shared
using System.Runtime.CompilerServices;

public sealed class Circle { }
public readonly struct Square { }

public static partial class Probe
{
    public static string Run() => Describe(new Shape(new Circle())) + "," + Describe(new Shape(new Square()));
}
//# form CustomUnion
[Union]
public sealed class Shape : IUnion
{
    public Shape(Circle value)
    {
        Value = value;
    }

    public Shape(in Square value)
    {
        Value = value;
    }

    public object Value { get; }
}

public static partial class Probe
{
    private static string Describe(Shape shape) => shape.Value is Circle ? "circle" : "square";
}
