// 扱わない派生を残す switch 式の CS8509 は抑止せず、実行時はその値で例外を投げる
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
//# form SwitchExpressionArms
public static partial class Probe
{
    private static string Describe(Shape shape) =>
        shape switch // #switch
        {
            Circle c => "circle " + c.Radius,
        };
}
