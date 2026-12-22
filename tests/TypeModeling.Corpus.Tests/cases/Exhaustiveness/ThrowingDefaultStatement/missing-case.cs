// default 節が throw だけの switch 文が扱わない派生を残すと、TYPMOD025(CS8509 に対応)が報告する
//@ expect CS8509 #switch
//@ prints circle 2,threw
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
    public static string Run() => Describe(new Circle(2)) + "," + Throwing(new Square(3));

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
//# form ThrowingDefaultSwitchStatement
public static partial class Probe
{
    private static string Describe(Shape shape)
    {
        switch (shape) // #switch
        {
            case Circle c:
                return "circle " + c.Radius;
            default:
                throw new InvalidOperationException();
        }
    }
}
