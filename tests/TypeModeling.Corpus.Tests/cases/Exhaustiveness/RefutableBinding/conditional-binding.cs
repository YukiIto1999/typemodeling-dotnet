// 反駁できる pattern の変数は、合った分岐でだけ確定する
//@ prints 2,other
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
    public static string Run() => Radius(new Circle(2)) + "," + Radius(new Square(3));
}
//# form ConditionalBinding
public static partial class Probe
{
    private static string Radius(Shape shape)
    {
        if (!(shape is Circle c))
        {
            return "other";
        }

        return c.Radius.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
//# form ConditionalBinding from CSharp9
public static partial class Probe
{
    private static string Radius(Shape shape)
    {
        if (shape is not Circle c)
        {
            return "other";
        }

        return c.Radius.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
