// guard を持つ arm は網羅に数えないので、switch 式の CS8509 を TYPMOD101 は抑止しない(TypeModeling の閉じた class は言語に閉じて見えないので、CS8846 ではなく CS8509 になる)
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
