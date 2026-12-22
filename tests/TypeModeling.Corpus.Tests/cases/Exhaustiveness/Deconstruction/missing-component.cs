// 成分の pattern が値を残せば CS8509 は残り、実行時はその値で例外を投げる
//@ expect CS8509 #switch
//@ prints circle 2,empty,threw
//# shared
using System;
using TypeModeling.Domain;

[Closed]
public abstract class Shape { }

public sealed class Circle : Shape
{
    public Circle(int radius) { Radius = radius; }

    public int Radius { get; }

    public void Deconstruct(out int radius) { radius = Radius; }
}

public sealed class Rectangle : Shape
{
    public Rectangle(int width, int height)
    {
        Width = width;
        Height = height;
    }

    public int Width { get; }

    public int Height { get; }
}

public static partial class Probe
{
    public static string Run() => Describe(new Circle(2)) + "," + Describe(new Rectangle(0, 4)) + "," + Throwing(new Rectangle(3, 4));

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
//# form PositionalSubpatterns
public static partial class Probe
{
    private static string Describe(Shape shape) =>
        shape switch // #switch
        {
            Circle(var radius) => "circle " + radius,
            Rectangle { Width: 0 } => "empty",
        };
}
