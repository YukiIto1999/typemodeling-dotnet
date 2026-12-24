// 全ての派生の後の基底型の到達できない arm への TYPMOD006(CS8510 に対応)の報告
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
}

public sealed class Square : Shape
{
    public Square(int side) { Side = side; }

    public int Side { get; }
}

public static partial class Probe
{
    public static string Run() => Describe(new Circle(2));
}
//# form UnreachableArm
public static partial class Probe
{
    private static string Describe(Shape shape)
    {
        switch (shape)
        {
            case Circle c:
                return "circle";
            case Square s:
                return "square";
            case Shape other: // #unreachable
                return "other";
        }

        throw new InvalidOperationException();
    }
}
//# form UnreachableArm from CSharp8
public static partial class Probe
{
    private static string Describe(Shape shape) =>
        shape switch
        {
            Circle c => "circle",
            Square s => "square",
            Shape other => "other", // #unreachable
        };
}
