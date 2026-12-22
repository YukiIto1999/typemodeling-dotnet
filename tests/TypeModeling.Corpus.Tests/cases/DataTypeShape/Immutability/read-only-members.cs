// get だけの property と readonly の field の case は作った後に変わらず、別の値は新しく作る
//@ prints 1;2;3
//# shared
using System.Runtime.CompilerServices;

//# form ReadOnlyMembers
[TypeModeling.Domain.Closed]
public abstract class Shape
{
    public const int Dimensions = 2;

    public static int Created;
}

public sealed class Circle : Shape
{
    public Circle(int radius) => Radius = radius;

    public int Radius { get; }

    public Circle WithRadius(int radius) => new Circle(radius);
}

public sealed class Square
{
    public readonly int Side;

    public Square(int side) => Side = side;
}

[Union]
public partial struct Figure
{
    partial void Case(Circle value);
    partial void Case(Square value);
}

public static class Probe
{
    public static string Run()
    {
        var circle = new Circle(1);
        var larger = circle.WithRadius(2);
        return circle.Radius + ";" + larger.Radius + ";" + new Square(3).Side;
    }
}
