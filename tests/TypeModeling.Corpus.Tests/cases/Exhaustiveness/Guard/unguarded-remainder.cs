// guard を持つ arm の後に同じ型の guard の無い arm があれば網羅で、C# 8 からの CS8846 を TYPMOD103 が抑止する
//@ prints big,small,square
//# shared
using System;
using TypeModeling.Domain;

[Closed]
public abstract class Shape { }

public sealed class Circle : Shape
{
    public Circle(int radius) { Radius = radius; }

    public int Radius { get; }
}

public sealed class Square : Shape
{
    public Square(int side) { Side = side; }

    public int Side { get; }
}

public static partial class Probe
{
    public static string Run() => Describe(new Circle(2)) + "," + Describe(new Circle(1)) + "," + Describe(new Square(3));
}
//# form GuardedArm
public static partial class Probe
{
    private static string Describe(Shape shape)
    {
        switch (shape)
        {
            case Circle c when c.Radius > 1:
                return "big";
            case Circle c:
                return "small";
            case Square s:
                return "square";
            default:
                throw new InvalidOperationException();
        }
    }
}
//# form GuardedArm from CSharp8
public static partial class Probe
{
    private static string Describe(Shape shape) =>
        shape switch
        {
            Circle c when c.Radius > 1 => "big",
            Circle c => "small",
            Square s => "square",
        };
}
