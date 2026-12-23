// 成分の pattern で分けた arm も入る網羅と閉じた class の全ての値を扱うときの CS8509 の抑止
//@ prints circle 2,empty,rectangle 3x4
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
    public static string Run() => Describe(new Circle(2)) + "," + Describe(new Rectangle(0, 4)) + "," + Describe(new Rectangle(3, 4));
}
//# form PositionalSubpatterns
public static partial class Probe
{
    private static string Describe(Shape shape) =>
        shape switch
        {
            Circle(var radius) => "circle " + radius,
            Rectangle { Width: 0 } => "empty",
            Rectangle r => "rectangle " + r.Width + "x" + r.Height,
        };
}
