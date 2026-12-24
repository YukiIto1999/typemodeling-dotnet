// 成分の pattern で全ての値を扱った後の基底型の到達できない arm への TYPMOD006(CS8510 に対応)の報告
//@ expect CS8510 #unreachable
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
    public static string Run() => Describe(new Circle(2));
}
//# form PositionalSubpatterns
public static partial class Probe
{
    private static string Describe(Shape shape) =>
        shape switch
        {
            Circle(var radius) => "circle " + radius,
            Rectangle { Width: 0 } => "empty",
            Rectangle r => "rectangle",
            Shape other => "other", // #unreachable
        };
}
