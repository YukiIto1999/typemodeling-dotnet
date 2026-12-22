// default 節が throw だけの switch 文が閉じた class の全ての派生を扱えば、何も報告しない
//@ prints circle 2,square 3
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
    public static string Run() => Describe(new Circle(2)) + "," + Describe(new Square(3));
}
//# form ThrowingDefaultSwitchStatement
public static partial class Probe
{
    private static string Describe(Shape shape)
    {
        switch (shape)
        {
            case Circle c:
                return "circle " + c.Radius;
            case Square s:
                return "square " + s.Side;
            default:
                throw new InvalidOperationException();
        }
    }
}
