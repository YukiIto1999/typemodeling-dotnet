// 閉じた class の全ての派生を扱う switch 式は網羅で、CS8509 を TYPMOD101 が抑止する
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
//# form SwitchExpressionArms
public static partial class Probe
{
    private static string Describe(Shape shape) =>
        shape switch
        {
            Circle c => "circle " + c.Radius,
            Square s => "square " + s.Side,
        };
}
