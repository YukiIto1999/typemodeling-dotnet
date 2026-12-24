// guard を持つ arm を網羅に数えないときの switch 式の CS8509 を TYPMOD101 が抑止しない形
// CS8846 でなく CS8509 になる理由: 言語に閉じて見えない TypeModeling の閉じた class
//@ requires CSharp8
//@ expect CS8509 #switch
//@ prints big,threw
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
    public static string Run() => Describe(new Circle(2)) + "," + Throwing(new Circle(1));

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
//# form GuardedArm
public static partial class Probe
{
    private static string Describe(Shape shape) =>
        shape switch // #switch
        {
            Circle c when c.Radius > 1 => "big",
            Square s => "square",
        };
}
