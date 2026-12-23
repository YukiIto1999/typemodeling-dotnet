// guard を持つ arm を網羅に数えないときの default 節が throw だけの switch 文の TYPMOD025(CS8509 に対応)の残り
//@ expect CS8509 #switch
//@ prints big,threw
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
    public static string Run() => Describe(new Circle(2)) + "," + Throwing(new Circle(1));

    private static string Throwing(Shape shape)
    {
        try
        {
            return Describe(shape);
        }
        catch (InvalidOperationException)
        {
            return "threw";
        }
    }
}
//# form GuardedArm
public static partial class Probe
{
    private static string Describe(Shape shape)
    {
        switch (shape) // #switch
        {
            case Circle c when c.Radius > 1:
                return "big";
            case Square s:
                return "square";
            default:
                throw new InvalidOperationException();
        }
    }
}
